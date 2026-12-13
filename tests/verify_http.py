"""Comprobaciones HTTP sobre una base temporal; no cambia la demostración del usuario."""

from getpass import getpass
from pathlib import Path
from html.parser import HTMLParser
import http.cookiejar, json, os, subprocess, tempfile, time, urllib.request, urllib.error, urllib.parse
import sys
from datetime import date, timedelta, datetime
from zoneinfo import ZoneInfo
from uuid import uuid4

sys.stdout.reconfigure(encoding="utf-8")
clave_demo = os.environ.get("SIGA_TEST_DEMO_PASSWORD") or getpass("Contraseña de demostración de SIGA: ")
root = Path(__file__).resolve().parents[1]
project = root / "src" / "Siga.Web"
base = "http://127.0.0.1:5187"
count = 0


def check(ok, message):
    global count
    if not ok:
        raise AssertionError(message)
    count += 1
    print("OK " + message, flush=True)


class HiddenInputs(HTMLParser):
    def __init__(self):
        super().__init__()
        self.values = {}

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if tag == "input" and a.get("type") == "hidden" and a.get("name"):
            self.values[a["name"]] = a.get("value", "")


class Client:
    def __init__(self):
        self.opener = urllib.request.build_opener(
            urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())
        )

    def request(self, path, method="GET", data=None, token=None, form=False, bearer=None):
        headers = {}
        if data is not None:
            data = urllib.parse.urlencode(data).encode() if form else json.dumps(data).encode()
            headers["Content-Type"] = "application/x-www-form-urlencoded" if form else "application/json"
        if bearer:
            headers["Authorization"] = "Bearer " + bearer
        if token:
            headers["X-CSRF-TOKEN"] = token
        try:
            r = self.opener.open(
                urllib.request.Request(base + path, data=data, method=method, headers=headers), timeout=10
            )
        except urllib.error.HTTPError as e:
            r = e
        raw = r.read()
        if r.headers.get("Content-Type", "").startswith("image/"):
            return r.status, raw, r.geturl()
        body = raw.decode("utf-8")
        try:
            value = json.loads(body)
        except json.JSONDecodeError:
            value = body
        return r.status, value, r.geturl()

    def login(self, email):
        status, html, _ = self.request("/Account/Login")
        parser = HiddenInputs()
        parser.feed(html)
        parser.values.update({"Input.Email": email, "Input.Password": clave_demo})
        status, body, url = self.request("/Account/Login", "POST", parser.values, form=True)
        check(
            status == 200 and "/Account/Login" not in url and email in body,
            "Ingreso real con formulario: " + email,
        )
        status, data, _ = self.request("/api/csrf")
        check(status == 200 and bool(data.get("token")), "Se obtiene protección de formulario autenticada")
        return data["token"]


with tempfile.TemporaryDirectory(prefix="siga-http-") as temp:
    logpath = Path(temp) / "server.log"
    env = os.environ.copy()
    env.update(
        {
            "ASPNETCORE_ENVIRONMENT": "Development",
            "Siga__DemoData": "true",
            "Siga__DatabasePath": str(Path(temp) / "checks.db"),
        }
    )
    for nombre in list(env):
        if nombre.casefold() in ("connectionstrings__sigapostgres", "siga__render", "siga__demoprivada"):
            env.pop(nombre)
    if "--postgres" in sys.argv:
        conexion = os.environ.get("SIGA_TEST_POSTGRES", "")
        campos = dict(p.split("=", 1) for p in conexion.split(";") if "=" in p)
        if campos.get("Host") != "127.0.0.1" or not campos.get("Database", "").startswith("siga_prueba_"):
            raise RuntimeError("Usá una base PostgreSQL local y nueva con prefijo siga_prueba_.")
        env["ConnectionStrings__SigaPostgres"] = conexion
    configuration = next((arg for arg in sys.argv[1:] if not arg.startswith("--")), "Debug")
    separar_api = "--api-separada" in sys.argv
    api_base = "http://127.0.0.1:5189"
    if separar_api:
        env["Siga__ApiUrl"] = api_base
    else:
        env.pop("Siga__ApiUrl", None)
    exe = project / "bin" / configuration / "net10.0" / "Siga.Web.dll"
    with logpath.open("w", encoding="utf-8") as log:
        process = subprocess.Popen(
            ["dotnet", str(exe), "--urls", base, "--contentRoot", str(project)],
            cwd=project,
            env=env,
            stdout=log,
            stderr=subprocess.STDOUT,
            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0,
        )
        api_process = None
        try:
            anonymous = Client()
            for _ in range(100):
                try:
                    if anonymous.request("/Account/Login")[0] == 200:
                        break
                except (urllib.error.URLError, TimeoutError):
                    if process.poll() is not None:
                        raise RuntimeError(logpath.read_text(encoding="utf-8"))
                    time.sleep(0.2)
            else:
                raise RuntimeError("La aplicación no inició: " + logpath.read_text(encoding="utf-8"))
            if separar_api:
                api_project = root / "src" / "Siga.Api"
                api_dll = api_project / "bin" / configuration / "net10.0" / "Siga.Api.dll"
                api_process = subprocess.Popen(
                    ["dotnet", str(api_dll), "--urls", api_base],
                    cwd=api_project,
                    env=env,
                    stdout=log,
                    stderr=subprocess.STDOUT,
                )
                for _ in range(100):
                    if anonymous.request("/api/empresas")[0] == 401:
                        break
                    if api_process.poll() is not None:
                        raise RuntimeError("La API terminó al iniciar")
                    time.sleep(0.2)
            check(anonymous.request("/api/empresas")[0] == 401, "La API rechaza usuarios anónimos con 401")
            html = anonymous.request("/Account/Login")[1]
            check('lang="es"' in html and "Ingresar a SIGA" in html, "El ingreso se entrega en español")
            parser = HiddenInputs()
            parser.feed(html)
            parser.values.update({"Input.Email": "admin@siga.demo", "Input.Password": "incorrecta"})
            bad = anonymous.request("/Account/Login", "POST", parser.values, form=True)
            check(
                bad[0] == 200 and "No se pudo ingresar" in bad[1], "La contraseña incorrecta no inicia sesión"
            )
            check(
                anonymous.request("/api/empresas")[0] == 401, "Un intento fallido mantiene el acceso cerrado"
            )

            admin = Client()
            csrf = admin.login("admin@siga.demo")
            status, empresas, _ = admin.request("/api/empresas")
            check(status == 200 and len(empresas) == 1, "La API lista únicamente la empresa asignada")
            empresa = empresas[0]["id"]
            establecimientos = admin.request(f"/api/empresas/{empresa}/establecimientos")[1]
            campo = next(e for e in establecimientos if e["nombre"] == "La Esperanza")
            check(admin.request(f"/empresas/{empresa}")[0] == 200, "Carga la pantalla de establecimientos")
            check(
                admin.request(f"/establecimientos/{campo['id']}")[0] == 200, "Carga la pantalla de potreros"
            )
            check(
                admin.request("/api/empresas", "POST", {"nombre": "Sin token"})[0] == 400,
                "Una modificación sin protección CSRF se rechaza",
            )
            check(
                admin.request(
                    f"/api/empresas/{empresa}/establecimientos",
                    "POST",
                    {
                        "nombre": "Negativo",
                        "ubicacion": "Prueba",
                        "responsable": "Prueba",
                        "superficieHectareas": -1,
                    },
                    csrf,
                )[0]
                == 400,
                "La validación de superficie también se aplica en la API",
            )

            data = {
                "nombre": "Campo HTTP",
                "ubicacion": "Ubicación de prueba",
                "responsable": "Responsable de prueba",
                "superficieHectareas": 70,
            }
            status, nuevo, _ = admin.request(f"/api/empresas/{empresa}/establecimientos", "POST", data, csrf)
            check(status == 201 and nuevo["id"] > 0, "Se crea un establecimiento por HTTP")
            est = nuevo["id"]
            ruta_campos = f"/api/empresas/{empresa}/establecimientos"
            ruta_punto = "/api/mapa/establecimientos"
            estado_campo = lambda: next(e for e in admin.request(ruta_campos)[1] if e["id"] == est)
            puntos_con_id = lambda cliente: [e for e in cliente.request(ruta_punto)[1] if e["id"] == est]
            check(
                estado_campo()["latitud"] is None and not puntos_con_id(admin),
                "Un establecimiento sin coordenadas no agrega un punto",
            )
            check(
                anonymous.request(ruta_punto)[0] == 401,
                "Los puntos de establecimientos requieren autenticación",
            )
            for coords, detalle in [
                ({"latitud": -34.4}, "Rechaza una ubicación de establecimiento incompleta"),
                ({"latitud": 91, "longitud": -56}, "Rechaza latitudes fuera de rango"),
                ({"latitud": -34.4, "longitud": 181}, "Rechaza longitudes fuera de rango"),
            ]:
                check(
                    admin.request(
                        ruta_campos, "POST", {**data, "nombre": "Coordenadas inválidas", **coords}, csrf
                    )[0]
                    == 400,
                    detalle,
                )
            editar = lambda: {
                **data,
                "version": estado_campo()["version"],
                "motivo": "Prueba de ubicación del mapa",
            }
            posicion = {"latitud": -34.44421, "longitud": -56.281}
            check(
                admin.request(f"{ruta_campos}/{est}", "PUT", {**editar(), **posicion}, csrf)[0] == 204
                and all(estado_campo()[k] == v for k, v in posicion.items()),
                "Persiste el punto del establecimiento",
            )
            check(
                len(puntos_con_id(admin)) == 1
                and not admin.request(f"/api/establecimientos/{est}/potreros")[1],
                "El mapa ubica un establecimiento aunque no tenga potreros",
            )
            check(
                admin.request(f"{ruta_campos}/{est}", "PUT", editar(), csrf)[0] == 204
                and all(estado_campo()[k] == v for k, v in posicion.items()),
                "Una edición anterior que no envía coordenadas no borra el punto",
            )
            check(
                admin.request(
                    f"{ruta_campos}/{est}", "PUT", {**editar(), "latitud": None, "longitud": None}, csrf
                )[0]
                == 204
                and not puntos_con_id(admin),
                "Quitar el punto lo retira del mapa",
            )
            check(
                admin.request(f"{ruta_campos}/{est}", "PUT", {**editar(), **posicion}, csrf)[0] == 204,
                "Se puede reponer el punto después de quitarlo",
            )
            potrero = {
                "nombre": "Potrero HTTP",
                "superficieHectareas": 12.5,
                "referenciaLimites": "Camino y alambrado",
            }
            status, creado, _ = admin.request(f"/api/establecimientos/{est}/potreros", "POST", potrero, csrf)
            check(status == 201, "Se crea un potrero por HTTP")
            pot = admin.request(f"/api/establecimientos/{est}/potreros")[1][0]
            potrero.update(
                {
                    "nombre": "Potrero HTTP corregido",
                    "version": pot["version"],
                    "motivo": "Corrección en la comprobación HTTP",
                }
            )
            check(
                admin.request(f"/api/establecimientos/{est}/potreros/{pot['id']}", "PUT", potrero, csrf)[0]
                == 204,
                "Se corrige el potrero conservando su versión anterior",
            )
            check(
                admin.request(f"/api/establecimientos/{est}/potreros/{pot['id']}", "PUT", potrero, csrf)[0]
                == 409,
                "La API informa conflicto para una versión antigua",
            )
            historia = admin.request(f"/api/empresas/{empresa}/historia")[1]
            check(
                any(c["accion"] == "Edición" and "Potrero HTTP" in c["antesJson"] for c in historia),
                "El cambio realizado por HTTP queda en auditoría",
            )
            check(
                "Potrero HTTP corregido" in admin.request(f"/establecimientos/{est}")[1],
                "La pantalla muestra el dato guardado por la API",
            )

            otro = Client()
            otrocsrf = otro.login("sur@siga.demo")
            for cliente, propia, ajena in [
                (admin, "Agro Norte", "Agro Sur"),
                (otro, "Agro Sur", "Agro Norte"),
            ]:
                status, portada, _ = cliente.request("/")
                check(
                    status == 200 and propia in portada and ajena not in portada,
                    f"Blazor muestra {propia} y respeta la sesión al consultar el directorio",
                )
            otraEmpresa = otro.request("/api/empresas")[1][0]["id"]
            check(
                admin.request(f"/api/empresas/{otraEmpresa}")[0] == 404,
                "No se consulta la empresa ajena cambiando la URL",
            )
            ficha_ajena = otro.request(f"/empresas/{empresa}")[1]
            check(
                "en tus accesos" in ficha_ajena and "La Esperanza" not in ficha_ajena,
                "La ficha Blazor protege los establecimientos de otra empresa",
            )
            check(
                otro.request(f"/api/establecimientos/{est}/potreros")[0] == 404,
                "No se listan potreros de otra empresa",
            )
            check(
                otro.request(
                    f"/api/estado/Potrero/{pot['id']}",
                    "POST",
                    {"version": pot["version"], "motivo": "Intento sin autorización"},
                    otrocsrf,
                )[0]
                == 404,
                "No se modifica un potrero ajeno por su identificador",
            )

            tecnico = Client()
            tecnicocsrf = tecnico.login("tecnico@siga.demo")
            check(
                not puntos_con_id(tecnico) and not puntos_con_id(otro),
                "El mapa no muestra puntos a un técnico sin asignación ni a otra empresa",
            )
            ficha_tecnico = tecnico.request(f"/empresas/{empresa}")[1]
            check(
                "La Esperanza" in ficha_tecnico
                and "El Omb" not in ficha_tecnico
                and "+ Nuevo establecimiento" not in ficha_tecnico,
                "La ficha filtra los campos y acciones del técnico",
            )
            status, ficha, _ = tecnico.request(f"/api/establecimientos/{campo['id']}/ficha")
            check(
                status == 200
                and ficha["establecimiento"]["id"] == campo["id"]
                and not ficha["establecimiento"]["puedeEditar"]
                and ficha["empresa"]["id"] == empresa
                and all(p["establecimientoId"] == campo["id"] for p in ficha["potreros"]),
                "La ficha del técnico reúne solo los potreros de su establecimiento",
            )
            check(
                tecnico.request(f"/api/establecimientos/{est}/ficha")[0] == 404
                and otro.request(f"/api/establecimientos/{est}/ficha")[0] == 404,
                "La ficha no expone datos de un campo sin asignar ni de otra empresa",
            )
            check(
                tecnico.request(
                    f"/api/establecimientos/{campo['id']}/potreros", "POST", potrero, tecnicocsrf
                )[0]
                == 403,
                "El técnico con acceso de consulta no puede crear potreros",
            )
            movil = Client()
            credenciales = {"email": "tecnico@siga.demo", "password": "incorrecta"}
            check(
                movil.request("/api/movil/sesion", "POST", credenciales)[0] == 401,
                "El ingreso móvil rechaza una contraseña incorrecta",
            )
            credenciales["password"] = clave_demo
            status, sesion, _ = movil.request("/api/movil/sesion", "POST", credenciales)
            check(
                status == 200 and sesion["tokenType"] == "Bearer" and sesion["accessToken"],
                "Identity entrega un token al iniciar sesión desde el móvil",
            )
            acceso = sesion["accessToken"]
            check(
                movil.request("/api/empresas", bearer="invalido")[0] == 401
                and movil.request("/api/empresas", bearer=acceso)[1] == tecnico.request("/api/empresas")[1],
                "El token móvil es obligatorio y conserva el filtro de empresas",
            )
            check(
                movil.request(f"/api/establecimientos/{est}/ficha", bearer=acceso)[0] == 404
                and movil.request(f"/api/establecimientos/{campo['id']}/ficha", bearer=acceso)[1] == ficha,
                "La lectura móvil conserva el filtro por establecimiento",
            )
            check(
                movil.request(
                    f"/api/establecimientos/{campo['id']}/potreros", "POST", potrero, bearer=acceso
                )[0]
                == 401,
                "El token de consulta móvil no autoriza escrituras",
            )
            tecs = tecnico.request(f"/api/empresas/{empresa}/establecimientos")[1]
            check(
                len(tecs) == 1 and tecs[0]["id"] == campo["id"],
                "El técnico recibe solo su establecimiento asignado",
            )
            check(
                tecnico.request(f"/api/empresas/{empresa}/establecimientos", "POST", data, tecnicocsrf)[0]
                == 403,
                "El técnico no puede crear establecimientos",
            )
            check(
                tecnico.request(f"/api/empresas/{empresa}/historia")[0] == 403,
                "El técnico no recibe la auditoría completa de la empresa",
            )
            ciclos = f"/api/potreros/{pot['id']}/campanas"
            hoy = datetime.now(ZoneInfo("America/Montevideo")).date()
            ciclo = {
                "nombre": "Soja HTTP",
                "cultivo": "Soja",
                "fechaInicio": (hoy - timedelta(days=10)).isoformat(),
            }
            check(admin.request(ciclos, "POST", ciclo)[0] == 400, "Abrir campañas exige protección CSRF")
            status, creada, _ = admin.request(ciclos, "POST", ciclo, csrf)
            check(status == 201 and creada["id"] > 0, "Se abre una campaña con persistencia real por HTTP")
            camp = admin.request(ciclos)[1][0]
            check(camp["fechaCierre"] is None, "La apertura no cierra automáticamente la campaña")
            check(
                "Soja HTTP" in admin.request(f"/potreros/{pot['id']}/campanas")[1],
                "La pantalla de campañas muestra lo guardado",
            )
            check(otro.request(ciclos)[0] == 404, "Otra empresa no accede a las campañas por URL")
            check(
                tecnico.request(ciclos)[0] == 404,
                "El técnico no accede a campañas de un establecimiento sin asignar",
            )
            asignado = admin.request(f"/api/establecimientos/{campo['id']}/potreros")[1][0]
            check(
                tecnico.request(f"/api/potreros/{asignado['id']}/campanas")[0] == 200,
                "El técnico sí consulta campañas del establecimiento asignado",
            )
            check(
                tecnico.request(f"/api/potreros/{asignado['id']}/campanas", "POST", ciclo, tecnicocsrf)[0]
                == 201,
                "Agronomía abre campañas en el establecimiento asignado",
            )
            ciclo.update(
                {
                    "nombre": "Soja HTTP corregida",
                    "version": camp["version"],
                    "motivo": "Corregir identificación del ciclo",
                }
            )
            ruta = ciclos + f"/{camp['id']}"
            check(
                admin.request(ruta, "PUT", ciclo, csrf)[0] == 204,
                "Se corrigen los datos de apertura por HTTP",
            )
            check(
                admin.request(ruta, "PUT", ciclo, csrf)[0] == 409,
                "La campaña rechaza una versión antigua por HTTP",
            )
            camp = admin.request(ciclos)[1][0]
            cierre = {
                "version": camp["version"],
                "fechaCierre": hoy.isoformat(),
                "resultado": "Cosecha",
                "produccionKg": 12000.5,
                "motivo": "Cosecha terminada y pesada",
            }
            invalido = dict(cierre, fechaCierre=(hoy - timedelta(days=11)).isoformat())
            check(
                admin.request(ruta + "/cierre", "POST", invalido, csrf)[0] == 400,
                "La API rechaza cerrar antes de abrir",
            )
            check(
                admin.request(ruta + "/cierre", "POST", dict(cierre, produccionKg=-1), csrf)[0] == 400,
                "La API rechaza producción negativa",
            )
            check(
                admin.request(ruta + "/cierre", "POST", cierre, csrf)[0] == 204,
                "Se cierra una campaña por HTTP",
            )
            check(
                admin.request(ruta + "/cierre", "POST", cierre, csrf)[0] == 409,
                "Un cierre repetido se rechaza sin duplicar resultados",
            )
            final = admin.request(ciclos)[1][0]
            check(
                final["produccionKg"] == 12000.5 and final["fechaCierre"] == hoy.isoformat(),
                "La producción en kg y fecha de cierre se conservan",
            )
            historia = admin.request(f"/api/empresas/{empresa}/historia")[1]
            check(
                any(
                    c["entidad"] == "Campaña" and c["accion"] == "Cierre" and c["antesJson"] for c in historia
                ),
                "El cierre conserva su estado anterior en auditoría",
            )
            # Recorrido operacional completo y administración de accesos, con datos descartables.
            cuenta = {
                "email": "operario.http@prueba.local",
                "claveInicial": clave_demo,
                "rol": 2,
                "activa": True,
                "establecimientos": [campo["id"]],
                "motivo": "Asignar operario a la prueba de campo",
            }
            miembros = f"/api/empresas/{empresa}/usuarios"
            check(
                admin.request(miembros, "POST", cuenta, csrf)[0] == 204,
                "Administración crea una cuenta y asigna sus establecimientos",
            )
            operador = Client()
            operatorcsrf = operador.login(cuenta["email"])
            listado = admin.request(miembros)[1]
            miembro = next(m for m in listado if m["email"] == cuenta["email"])
            check(tecnico.request(miembros)[0] == 403, "Agronomía no administra accesos de empresa")
            adminMiembro = next(m for m in listado if m["email"] == "admin@siga.demo")
            check(
                admin.request(
                    miembros,
                    "POST",
                    {
                        "email": "admin@siga.demo",
                        "rol": 2,
                        "activa": True,
                        "version": adminMiembro["version"],
                        "motivo": "Intento de quitar el último administrador",
                    },
                    csrf,
                )[0]
                == 400,
                "Se conserva al menos un administrador activo",
            )
            check(
                admin.request(
                    miembros,
                    "POST",
                    dict(cuenta, claveInicial="", version=miembro["version"], establecimientos=[est]),
                    csrf,
                )[0]
                == 204,
                "Una cuenta existente conserva su clave y puede cambiar asignaciones",
            )
            miembro = next(m for m in admin.request(miembros)[1] if m["email"] == cuenta["email"])
            check(
                admin.request(
                    miembros,
                    "POST",
                    dict(cuenta, claveInicial="", version=miembro["version"], establecimientos=[campo["id"]]),
                    csrf,
                )[0]
                == 204,
                "La asignación vuelve al campo autorizado",
            )
            operativo = admin.request(f"/api/potreros/{asignado['id']}/campanas")[1][0]
            cuadernoRuta = f"/api/campanas/{operativo['id']}/cuaderno"
            uid = miembro["usuarioId"]
            foto = (
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl6jEAAAAAASUVORK5CYII="
            )
            evento = {
                "operacionId": str(uuid4()),
                "tipo": "Plaga HTTP",
                "descripcion": "Insectos observados durante la recorrida",
                "fechaOcurrencia": (hoy - timedelta(days=3)).isoformat() + "T12:00:00-03:00",
                "latitud": -33.248,
                "longitud": -57.962,
                "fotos": [
                    {
                        "base64": foto,
                        "autorCaptura": "Operario de prueba",
                        "origenDatos": "Foto de prueba declarada",
                    }
                ],
            }
            eventos = f"/api/campanas/{operativo['id']}/eventos"
            check(
                operador.request(eventos, "POST", evento)[0] == 400,
                "Las observaciones también requieren CSRF",
            )
            status, ev, _ = operador.request(eventos, "POST", evento, operatorcsrf)
            check(status == 200, "El operario registra un evento con fotografía")
            check(
                operador.request(eventos, "POST", evento, operatorcsrf)[1]["id"] == ev["id"],
                "Un reenvío HTTP no duplica la observación",
            )
            check(
                operador.request(
                    eventos, "POST", dict(evento, descripcion="Otro contenido con igual UUID"), operatorcsrf
                )[0]
                == 409,
                "Un identificador usado con otro contenido informa conflicto",
            )
            cuaderno = admin.request(cuadernoRuta)[1]
            evVista = cuaderno["eventos"][0]
            fid = evVista["fotos"][0]["id"]
            import base64

            check(
                admin.request(f"/api/fotos/{fid}")[1] == base64.b64decode(foto),
                "Se recupera el archivo fotográfico original por HTTP",
            )
            check(otro.request(f"/api/fotos/{fid}")[0] == 404, "La fotografía exige acceso a su empresa")
            token_campo = movil.request(
                "/api/movil/sesion", "POST", {"email": cuenta["email"], "password": credenciales["password"]}
            )[1]["accessToken"]
            captura = f"/api/movil/campanas/{operativo['id']}/captura"
            entrada_movil = f"/api/movil/campanas/{operativo['id']}/observaciones"
            check(
                movil.request("/api/movil/cuenta", bearer=token_campo)[1]["id"] == uid
                and movil.request(captura, bearer=token_campo)[1]["potrero"] == asignado["nombre"],
                "La cuenta móvil de operario prepara su campaña asignada",
            )
            check(
                operador.request(captura)[0] == 401
                and operador.request(entrada_movil, "POST", evento, operatorcsrf)[0] == 401,
                "Las rutas móviles de campo requieren Bearer en lugar de la cookie web",
            )
            check(
                movil.request(f"/api/movil/campanas/{camp['id']}/captura", bearer=token_campo)[0] == 404,
                "El operario no prepara campañas fuera de su asignación",
            )
            evento_movil = dict(
                evento, operacionId=str(uuid4()), descripcion="Observación móvil con evidencia"
            )
            status, resultado, _ = movil.request(entrada_movil, "POST", evento_movil, bearer=token_campo)
            repetido = movil.request(entrada_movil, "POST", evento_movil, bearer=token_campo)
            observaciones = [
                e
                for e in admin.request(cuadernoRuta)[1]["eventos"]
                if e["descripcion"] == evento_movil["descripcion"]
            ]
            check(
                status == 200
                and repetido[:2] == (200, resultado)
                and len(observaciones) == 1
                and len(observaciones[0]["fotos"]) == 1
                and observaciones[0]["latitud"] == evento["latitud"],
                "El reintento móvil conserva una sola observación con su foto y GPS",
            )
            noche = dict(
                evento_movil,
                operacionId=str(uuid4()),
                descripcion="Observación en la noche uruguaya",
                fechaOcurrencia=(hoy - timedelta(days=1)).isoformat() + "T21:43:00-03:00",
            )
            noche["fechaOcurrencia"] = (
                datetime.fromisoformat(noche["fechaOcurrencia"]).astimezone(ZoneInfo("UTC")).isoformat()
            )
            guardada_noche = movil.request(entrada_movil, "POST", noche, bearer=token_campo)
            check(
                guardada_noche[0] == 200
                and movil.request(entrada_movil, "POST", noche, bearer=token_campo)[:2] == guardada_noche[:2]
                and sum(
                    e["descripcion"] == noche["descripcion"]
                    for e in admin.request(cuadernoRuta)[1]["eventos"]
                )
                == 1,
                "El día UTC siguiente conserva una sola observación de la noche de Uruguay",
            )
            futura = dict(
                noche,
                operacionId=str(uuid4()),
                fechaOcurrencia=(datetime.now(ZoneInfo("UTC")) + timedelta(hours=2)).isoformat(),
            )
            check(
                movil.request(entrada_movil, "POST", futura, bearer=token_campo)[0] == 400,
                "Se rechaza un instante de ocurrencia realmente futuro",
            )
            tarea = {
                "operacionId": str(uuid4()),
                "tipo": "Tratamiento HTTP",
                "descripcion": "Intervención indicada por agronomía",
                "eventoId": ev["id"],
                "responsable": "Operario HTTP",
                "asignadoUsuarioId": uid,
                "fechaPrevista": (hoy - timedelta(days=2)).isoformat(),
            }
            tareaRuta = f"/api/campanas/{operativo['id']}/tareas"
            check(
                operador.request(tareaRuta, "POST", tarea, operatorcsrf)[0] == 403,
                "Operarios no planifican tratamientos",
            )
            status, t, _ = tecnico.request(tareaRuta, "POST", tarea, tecnicocsrf)
            check(status == 200, "Agronomía indica una intervención vinculada al evento")
            task = next(x for x in admin.request(cuadernoRuta)[1]["tareas"] if x["id"] == t["id"])
            check(
                datetime.fromisoformat(task["fechaRegistroUtc"]).date() >= hoy - timedelta(days=1),
                "La tarea expone su registro de servidor separado de la fecha prevista",
            )
            jornada = {
                "operacionId": str(uuid4()),
                "versionTarea": task["version"],
                "fecha": (hoy - timedelta(days=2)).isoformat(),
                "ejecutor": "Operario HTTP",
                "trabajoRealizado": "Primer sector del tratamiento completado",
                "recursos": [
                    {
                        "clase": "Insumo",
                        "nombre": "Producto de prueba",
                        "cantidad": 2,
                        "unidad": "L",
                        "costoUnitario": 0,
                    }
                ],
            }
            jRuta = f"/api/tareas/{t['id']}/jornadas"
            status, movil_tarea, _ = tecnico.request(
                tareaRuta,
                "POST",
                dict(tarea, operacionId=str(uuid4()), descripcion="Trabajo asignado para móvil"),
                tecnicocsrf,
            )
            avisos = movil.request("/api/movil/tareas/asignadas", bearer=token_campo)[1]
            token_admin = movil.request(
                "/api/movil/sesion", "POST", {"email": "admin@siga.demo", "password": clave_demo}
            )[1]["accessToken"]
            check(
                sum(
                    a["id"] == movil_tarea["id"]
                    and a["campanaId"] == operativo["id"]
                    and a["fechaPrevista"] == tarea["fechaPrevista"]
                    and a["estado"] == "Pendiente"
                    and a["descripcion"] == "Trabajo asignado para móvil"
                    for a in avisos
                )
                == 1
                and movil.request("/api/movil/tareas/asignadas", bearer=token_admin)[1] == []
                and anonymous.request("/api/movil/tareas/asignadas")[0] == 401,
                "Los avisos de tareas salen una vez y solo para el operario asignado",
            )
            ruta_chat = "/api/chat/consulta"
            consulta_tareas = {"pregunta": "¿Qué tareas me quedan?"}
            sin_asignar = tecnico.request(
                tareaRuta,
                "POST",
                dict(
                    tarea,
                    operacionId=str(uuid4()),
                    asignadoUsuarioId=None,
                    tipo="Tarea exclusiva de administración",
                    descripcion="Trabajo todavía sin asignación",
                ),
                tecnicocsrf,
            )
            check(sin_asignar[0] == 200, "Se prepara otra tarea para comprobar el alcance del chat")
            chat_admin = admin.request(ruta_chat, "POST", consulta_tareas, csrf)
            chat_operario = movil.request(ruta_chat, "POST", consulta_tareas, bearer=token_campo)
            check(
                anonymous.request(ruta_chat, "POST", consulta_tareas)[0] == 401
                and admin.request(ruta_chat, "POST", consulta_tareas)[0] == 400
                and chat_admin[0] == chat_operario[0] == 200
                and any("Tarea exclusiva" in f["titulo"] for f in chat_admin[1]["fuentes"])
                and all("Tarea exclusiva" not in f["titulo"] for f in chat_operario[1]["fuentes"])
                and any("Trabajo asignado para móvil" in f["detalle"] for f in chat_operario[1]["fuentes"]),
                "El chat de tareas requiere CSRF web o Bearer y consulta datos reales por rol",
            )
            nuevas = movil.request(
                ruta_chat, "POST", {"pregunta": "¿Me llegó alguna tarea nueva?"}, bearer=token_campo
            )
            check(
                nuevas[0] == 200
                and nuevas[1]["fuentes"] == chat_operario[1]["fuentes"]
                and "tareas vigentes" in nuevas[1]["texto"],
                "La consulta natural de tarea nueva muestra solamente las tareas asignadas",
            )
            consulta_obs = {
                "pregunta": "¿Qué observaciones hay en este potrero?",
                "campanaId": operativo["id"],
            }
            chat_obs = movil.request(ruta_chat, "POST", consulta_obs, bearer=token_campo)
            check(
                chat_obs[0] == 200
                and any("Observación móvil" in f["titulo"] for f in chat_obs[1]["fuentes"])
                and all("#observacion-" in f["ruta"] for f in chat_obs[1]["fuentes"])
                and otro.request(ruta_chat, "POST", consulta_obs, otrocsrf)[0] == 404,
                "El chat cita la observación exacta y rechaza una campaña ajena",
            )
            check(
                movil.request("/api/chat/potreros", bearer=token_campo)[0] == 200
                and movil.request(ruta_chat, bearer=token_campo)[0] == 405
                and "Análisis de fotos no disponible"
                in movil.request(ruta_chat, "POST", {"pregunta": "analizar foto"}, bearer=token_campo)[1][
                    "texto"
                ],
                "Se deshabilita GET de preguntas y el chat declara que no analiza fotos",
            )
            prueba1 = dict(noche, operacionId=str(uuid4()), descripcion="Prueba Offline 1")
            prueba2 = dict(noche, operacionId=str(uuid4()), descripcion="Prueba Ófline 2")
            primera = movil.request(entrada_movil, "POST", prueba1, bearer=token_campo)
            segunda = movil.request(entrada_movil, "POST", prueba2, bearer=token_campo)
            check(primera[0] == segunda[0] == 200, "Se preparan dos observaciones similares")
            query = {"pregunta": "te llegó la observación PRUEBA OFLINE"}
            ambigua = movil.request(ruta_chat, "POST", query, bearer=token_campo)[1]
            check(
                len(ambigua["fuentes"]) == 2
                and "¿Cuál" in ambigua["texto"]
                and all(f["registrada"].endswith("21:43:00") and f["recibida"] for f in ambigua["fuentes"])
                and {f["ruta"].split("#")[-1] for f in ambigua["fuentes"]}
                == {f"observacion-{primera[1]['id']}", f"observacion-{segunda[1]['id']}"},
                "El chat distingue coincidencias por descripción, fecha, hora y enlace exacto",
            )
            unica = movil.request(
                ruta_chat,
                "POST",
                {
                    "pregunta": "te llegó la observación prueba ofline 1",
                    "pendientes": [prueba1["operacionId"], str(uuid4())],
                },
                bearer=token_campo,
            )[1]
            check(
                len(unica["fuentes"]) == 1
                and unica["recibidas"] == [prueba1["operacionId"]]
                and "no identifica por sí sola" in unica["texto"],
                "Solo el identificador propio confirma el envío y la descripción filtra un registro",
            )
            tecnica = tecnico.request(
                ruta_chat, "POST", dict(query, pendientes=[prueba1["operacionId"]]), tecnicocsrf
            )[1]
            check(
                len(tecnica["fuentes"]) == 2 and not tecnica["recibidas"],
                "El técnico ve observaciones autorizadas pero no confirma un UUID ajeno",
            )
            reciente = admin.request(
                ruta_chat, "POST", {"pregunta": "¿qué observaciones te llegaron en estos minutos?"}, csrf
            )[1]
            check(
                "15 minutos" in reciente["texto"]
                and any("Prueba Offline 1" in f["titulo"] for f in reciente["fuentes"]),
                "La consulta reciente usa recepción del servidor y no exige elegir potrero",
            )
            if "--postgres" not in sys.argv:
                # Solo ajustamos fechas de recepción en la SQLite temporal de este ensayo.
                import sqlite3
                from datetime import timezone

                ids = (primera[1]["id"], segunda[1]["id"])
                with sqlite3.connect(Path(temp) / "checks.db") as db:
                    anteriores = db.execute("SELECT Id, FechaRecepcionUtc FROM Eventos").fetchall()
                    ahora_prueba = datetime.now(timezone.utc).replace(tzinfo=None)
                    db.execute(
                        "UPDATE Eventos SET FechaRecepcionUtc = ?",
                        ((ahora_prueba - timedelta(minutes=30)).isoformat(sep=" "),),
                    )
                    for registro, minutos in zip(ids, (3, 10)):
                        db.execute(
                            "UPDATE Eventos SET FechaRecepcionUtc = ? WHERE Id = ?",
                            ((ahora_prueba - timedelta(minutes=minutos)).isoformat(sep=" "), registro),
                        )
                try:
                    cinco = movil.request(
                        ruta_chat,
                        "POST",
                        {"pregunta": "¿Qué observaciones te llegaron hace 5 minutos?"},
                        bearer=token_campo,
                    )[1]
                    recien = movil.request(
                        ruta_chat,
                        "POST",
                        {"pregunta": "¿Qué observaciones te llegaron recién?"},
                        bearer=token_campo,
                    )[1]
                    rutas_cinco = {f["ruta"].split("#")[-1] for f in cinco["fuentes"]}
                    rutas_recien = {f["ruta"].split("#")[-1] for f in recien["fuentes"]}
                    check(
                        "5 minutos" in cinco["texto"] and rutas_cinco == {f"observacion-{ids[0]}"},
                        "Hace 5 minutos: incluye recepción de hace 3, excluye la de hace 10",
                    )
                    check(
                        "15 minutos" in recien["texto"] and rutas_recien == {f"observacion-{i}" for i in ids},
                        "Recién conserva 15 minutos y encuentra ambas recepciones ficticias",
                    )
                finally:
                    with sqlite3.connect(Path(temp) / "checks.db") as db:
                        db.executemany(
                            "UPDATE Eventos SET FechaRecepcionUtc = ? WHERE Id = ?",
                            [(fecha, i) for i, fecha in anteriores],
                        )
            check(
                movil.request(
                    ruta_chat, "POST", {"pregunta": "observaciones hace 0 minutos"}, bearer=token_campo
                )[0]
                == 400,
                "La ventana explícita inválida no se amplía silenciosamente",
            )
            secreto = "te llegó la observación PRIVADOCONSULTA" + str(uuid4()).replace("-", "")
            inexistente = movil.request(ruta_chat, "POST", {"pregunta": secreto}, bearer=token_campo)[1]
            check(
                not inexistente["fuentes"] and "No puedo confirmar" in inexistente["texto"],
                "Si no hay evidencia no confirma el envío",
            )
            log_actual = logpath.read_text(encoding="utf-8")
            check(
                "PRIVADOCONSULTA" not in log_actual
                and inexistente["texto"] not in log_actual
                and "Prueba Offline 1" not in log_actual,
                "Las preguntas y respuestas no aparecen en logs del servidor o proxy",
            )
            sin_asignar_id = sin_asignar[1]["id"]
            sin_asignar_v = next(
                x for x in admin.request(cuadernoRuta)[1]["tareas"] if x["id"] == sin_asignar_id
            )
            check(
                tecnico.request(
                    f"/api/tareas/{sin_asignar_id}/estado",
                    "POST",
                    {
                        "version": sin_asignar_v["version"],
                        "estado": "Cancelada",
                        "motivo": "Terminar prueba de chat",
                    },
                    tecnicocsrf,
                )[0]
                == 204,
                "Se cierra la tarea de prueba de permisos del chat",
            )
            lista_movil = movil.request(captura, bearer=token_campo)[1]["tareas"]
            tarea_para_movil = next(t for t in lista_movil if t["id"] == movil_tarea["id"])
            ruta_jornada = f"/api/movil/tareas/{movil_tarea['id']}/jornadas"
            trabajo_movil = dict(jornada, operacionId=str(uuid4()), versionTarea=tarea_para_movil["version"])
            estado, registrada, _ = movil.request(ruta_jornada, "POST", trabajo_movil, bearer=token_campo)
            repetida = movil.request(ruta_jornada, "POST", trabajo_movil, bearer=token_campo)
            check(
                status == 200 and estado == 200 and repetida[:2] == (200, registrada),
                "Una jornada del operario por Bearer se reintenta con el mismo identificador",
            )
            estado, _, _ = movil.request(
                ruta_jornada, "POST", dict(trabajo_movil, operacionId=str(uuid4())), bearer=token_campo
            )
            check(estado == 409, "Una jornada móvil nueva con versión obsoleta conserva el conflicto")
            pendiente = dict(
                trabajo_movil, operacionId=str(uuid4()), trabajoRealizado="Jornada revisada por el operario"
            )
            ruta_revision = ruta_jornada + "/pendientes/" + pendiente["operacionId"]
            check(
                operador.request(ruta_revision)[0] == 401
                and movil.request(ruta_jornada, "POST", pendiente, bearer=token_campo)[0] == 409,
                "La revisión exige sesión móvil y la jornada sin confirmar mantiene el conflicto",
            )
            revision = movil.request(ruta_revision, bearer=token_campo)[1]
            captura_actualizada = movil.request(
                f"{captura}?tareaAbiertaId={movil_tarea['id']}", bearer=token_campo
            )[1]
            tarea_actualizada = next(t for t in captura_actualizada["tareas"] if t["id"] == movil_tarea["id"])
            check(
                captura_actualizada["tareaNoDisponible"] is None
                and tarea_actualizada["version"] == revision["version"]
                and tarea_actualizada["version"] != pendiente["versionTarea"],
                "Actualizar una jornada abierta devuelve la versión vigente de la tarea",
            )
            reenvio = {"versionConfirmada": revision["version"], "jornada": pendiente}
            check(
                revision["estado"] == "Disponible"
                and revision["version"] != pendiente["versionTarea"]
                and revision["descripcion"] == "Trabajo asignado para móvil",
                "El operario consulta la tarea actual antes de confirmar un reenvío",
            )
            check(
                movil.request(
                    ruta_jornada + "/reenvio",
                    "POST",
                    dict(reenvio, versionConfirmada=pendiente["versionTarea"]),
                    bearer=token_campo,
                )[0]
                == 409,
                "Confirmar con una versión desactualizada conserva el conflicto",
            )
            reenviada = movil.request(ruta_jornada + "/reenvio", "POST", reenvio, bearer=token_campo)
            repetida = movil.request(ruta_jornada + "/reenvio", "POST", reenvio, bearer=token_campo)
            lista = next(x for x in admin.request(cuadernoRuta)[1]["tareas"] if x["id"] == movil_tarea["id"])
            check(
                reenviada[0] == 200
                and reenviada[:2] == repetida[:2]
                and movil.request(ruta_revision, bearer=token_campo)[1]["estado"] == "Recibida"
                and sum(j["trabajoRealizado"] == pendiente["trabajoRealizado"] for j in lista["jornadas"])
                == 1,
                "El reenvío conserva el trabajo y la confirmación repetida devuelve la misma jornada",
            )
            check(
                movil.request(ruta_jornada, "POST", pendiente, bearer=token_campo)[:2] == reenviada[:2]
                and movil.request(
                    ruta_jornada + "/reenvio",
                    "POST",
                    dict(reenvio, jornada=dict(pendiente, trabajoRealizado="Otro contenido")),
                    bearer=token_campo,
                )[0]
                == 409,
                "La revisión conserva la identidad del envío original y rechaza cambios de contenido",
            )
            check(
                tecnico.request(
                    f"/api/tareas/{movil_tarea['id']}/estado",
                    "POST",
                    {
                        "version": lista["version"],
                        "estado": "Finalizada",
                        "motivo": "Finalizar tarea de prueba",
                    },
                    tecnicocsrf,
                )[0]
                == 204,
                "La tarea de prueba queda finalizada",
            )
            ruta_bloqueada = ruta_jornada + "/pendientes/" + str(uuid4())
            check(
                movil.request(ruta_bloqueada, bearer=token_campo)[1]["estado"] == "Bloqueada"
                and movil.request(ruta_revision, bearer=token_campo)[1]["estado"] == "Recibida",
                "El cierre bloquea jornadas nuevas y conserva la confirmación de las ya guardadas",
            )
            captura_cerrada = movil.request(
                f"{captura}?tareaAbiertaId={movil_tarea['id']}", bearer=token_campo
            )[1]
            check(
                captura_cerrada["tareaNoDisponible"]
                == {"id": movil_tarea["id"], "motivo": "La tarea está finalizada."}
                and all(t["id"] != movil_tarea["id"] for t in captura_cerrada["tareas"]),
                "Actualizar explica el cierre y retira la tarea del listado disponible",
            )
            check(
                all(
                    a["id"] != movil_tarea["id"]
                    for a in movil.request("/api/movil/tareas/asignadas", bearer=token_campo)[1]
                ),
                "Una tarea finalizada deja de aparecer como aviso disponible",
            )
            otra_cuenta = movil.request(
                "/api/movil/sesion", "POST", {"email": "sur@siga.demo", "password": credenciales["password"]}
            )[1]["accessToken"]
            ajena = movil.request(ruta_revision, bearer=otra_cuenta)[1]
            check(
                ajena["estado"] == "Bloqueada" and ajena["version"] is None and ajena["descripcion"] is None,
                "Consultar un pendiente ajeno no revela la tarea ni confirma la jornada",
            )
            check(
                operador.request(jRuta, "POST", jornada, operatorcsrf)[0] == 200,
                "El ejecutor asignado registra una jornada con recursos",
            )
            check(
                operador.request(jRuta, "POST", jornada, operatorcsrf)[0] == 200,
                "Reintentar la jornada devuelve la operación confirmada",
            )
            task = next(x for x in admin.request(cuadernoRuta)[1]["tareas"] if x["id"] == t["id"])
            jornada2 = dict(
                jornada,
                operacionId=str(uuid4()),
                versionTarea=task["version"],
                fecha=(hoy - timedelta(days=1)).isoformat(),
                costoTrabajo=100,
                moneda="UYU",
                recursos=[
                    {
                        "clase": "Maquinaria",
                        "nombre": "Equipo HTTP",
                        "cantidad": 2,
                        "unidad": "horas",
                        "costoUnitario": 25,
                    }
                ],
            )
            check(
                operador.request(jRuta, "POST", jornada2, operatorcsrf)[0] == 403,
                "El operario no incorpora precios reservados",
            )
            check(
                admin.request(jRuta, "POST", jornada2, csrf)[0] == 200,
                "Administración registra la segunda jornada con costos",
            )
            vista = operador.request(cuadernoRuta)[1]
            check(
                all(j["fechaRecepcionUtc"] and j["fecha"] for t in vista["tareas"] for j in t["jornadas"]),
                "El cuaderno incluye fecha de recepción y día de ejecución sin alterar los permisos",
            )
            check(
                not vista["puedeVerCostos"]
                and vista["costos"] == []
                and all(j["total"] is None for j in vista["tareas"][0]["jornadas"]),
                "La respuesta del operario no filtra importes reservados",
            )
            task = next(x for x in admin.request(cuadernoRuta)[1]["tareas"] if x["id"] == t["id"])
            check(
                tecnico.request(
                    f"/api/tareas/{t['id']}/estado",
                    "POST",
                    {
                        "version": task["version"],
                        "estado": "Finalizada",
                        "motivo": "Trabajo de ambas jornadas completado",
                    },
                    tecnicocsrf,
                )[0]
                == 204,
                "Agronomía finaliza la intervención de varias jornadas",
            )
            evaluacion = {
                "fecha": hoy.isoformat(),
                "resultado": "Favorable",
                "observaciones": "En la revisión se observa disminución del problema",
            }
            check(
                tecnico.request(f"/api/tareas/{t['id']}/evaluaciones", "POST", evaluacion, tecnicocsrf)[0]
                == 200,
                "La revisión posterior se registra por separado",
            )
            vista = admin.request(cuadernoRuta)[1]
            check(
                vista["costos"][0]["total"] == 150
                and next(x for x in vista["tareas"] if x["id"] == t["id"])["evaluaciones"][0][
                    "diasDesdeUltimaJornada"
                ]
                == 1,
                "El total y el tiempo hasta revisión se calculan con datos reales",
            )
            mapa = admin.request("/api/mapa")[1]
            check(any(r["eventos"] for r in mapa), "El mapa recibe eventos con ubicación autorizada")
            geo = json.dumps(
                {
                    "type": "Polygon",
                    "coordinates": [
                        [[-57.962, -33.248], [-57.96, -33.248], [-57.96, -33.246], [-57.962, -33.248]]
                    ],
                }
            )
            version = admin.request(f"/api/potreros/{asignado['id']}")[1]["version"]
            check(
                tecnico.request(
                    f"/api/potreros/{asignado['id']}/limites",
                    "POST",
                    {"version": version, "geoJson": geo, "motivo": "Delimitar área agrícola de prueba"},
                    tecnicocsrf,
                )[0]
                == 204,
                "Agronomía conserva un límite geográfico con historial",
            )
            ruta_potreros = f"/api/establecimientos/{campo['id']}/potreros"
            base_potrero = {
                "nombre": "Potrero para ubicar",
                "superficieHectareas": 12,
                "referenciaLimites": "Alambrado de la prueba",
            }
            estado, creado, _ = admin.request(ruta_potreros, "POST", base_potrero, csrf)
            potrero_id = creado["id"]
            ruta_potrero = f"/api/potreros/{potrero_id}"
            ruta_punto = ruta_potrero + "/ubicacion"
            entrada = next(r for r in admin.request("/api/mapa")[1] if r["potrero"]["id"] == potrero_id)
            check(
                estado == 201
                and entrada["potrero"]["latitud"] is None
                and entrada["potrero"]["longitud"] is None
                and entrada["puedeEditarUbicacion"],
                "El administrador crea sin coordenadas y lo encuentra en el mapa",
            )
            for cuenta_mapa, token_mapa in [(tecnico, tecnicocsrf), (operador, operatorcsrf)]:
                entrada_lectura = next(
                    r for r in cuenta_mapa.request("/api/mapa")[1] if r["potrero"]["id"] == potrero_id
                )
                check(
                    not entrada_lectura["puedeEditarUbicacion"]
                    and cuenta_mapa.request(
                        ruta_punto,
                        "PUT",
                        {"latitud": -33, "longitud": -57, "version": entrada["potrero"]["version"]},
                        token_mapa,
                    )[0]
                    == 403
                    and cuenta_mapa.request(ruta_potreros, "POST", base_potrero, token_mapa)[0] == 403,
                    "La API rechaza el alta y la ubicación fuera de administración",
                )
            punto = {"latitud": -33.25, "longitud": -57.95, "version": entrada["potrero"]["version"]}
            check(
                admin.request(ruta_punto, "PUT", punto)[0] == 400
                and admin.request(ruta_punto, "PUT", dict(punto, longitud=None), csrf)[0] == 400,
                "Guardar el punto exige protección de formulario y coordenadas completas",
            )
            check(
                admin.request(ruta_punto, "PUT", punto, csrf)[0] == 204
                and admin.request(ruta_punto, "PUT", punto, csrf)[0] == 409,
                "Se guarda el punto y se rechaza una versión anterior",
            )
            ruta_edicion = f"{ruta_potreros}/{potrero_id}"
            ruta_limites = ruta_potrero + "/limites"
            ruta_historia = f"/api/empresas/{empresa}/historia"
            ubicado = admin.request(ruta_potrero)[1]
            auditoria_antes = admin.request(ruta_historia)[1]
            for motivo in ("", "     ", "abcd", "x" * 301):
                edicion = dict(
                    base_potrero,
                    nombre="Cambiar con motivo inválido",
                    version=ubicado["version"],
                    motivo=motivo,
                )
                limite = {"version": ubicado["version"], "geoJson": geo, "motivo": motivo}
                check(
                    admin.request(ruta_edicion, "PUT", edicion, csrf)[0] == 400
                    and admin.request(ruta_limites, "POST", limite, csrf)[0] == 400
                    and admin.request(ruta_potrero)[1] == ubicado
                    and admin.request(ruta_historia)[1] == auditoria_antes,
                    f"El motivo inválido de longitud {len(motivo)} no cambia el potrero ni genera auditoría",
                )
            for motivo in ("abcde", "x" * 300):
                ubicacion_actual = admin.request(ruta_potrero)[1]
                check(
                    admin.request(
                        ruta_limites,
                        "POST",
                        {"version": ubicacion_actual["version"], "geoJson": geo, "motivo": motivo},
                        csrf,
                    )[0]
                    == 204,
                    f"La API guarda el límite con motivo de {len(motivo)} caracteres",
                )
                con_limites = admin.request(ruta_potrero)[1]
                check(
                    admin.request(
                        ruta_edicion,
                        "PUT",
                        dict(base_potrero, version=con_limites["version"], motivo=motivo),
                        csrf,
                    )[0]
                    == 204,
                    f"La API edita el potrero con motivo de {len(motivo)} caracteres",
                )
            editado = admin.request(ruta_potrero)[1]
            auditoria_potrero = [
                c
                for c in admin.request(ruta_historia)[1]
                if c["entidad"] == "Potrero"
                and c["registroId"] == potrero_id
                and c["accion"] in ("Límites actualizados", "Edición")
            ]
            check(
                editado["latitud"] == punto["latitud"]
                and editado["longitud"] == punto["longitud"]
                and editado["limitesGeoJson"] == geo
                and sorted(len(c["motivo"]) for c in auditoria_potrero) == [5, 5, 300, 300],
                "La ficha conserva punto y polígono y ambos cambios válidos quedan auditados",
            )
            previo = admin.request(f"/api/potreros/{asignado['id']}")[1]
            puntos_establecimientos = admin.request("/api/mapa/establecimientos")[1]
            mover = dict(punto, latitud=-33.26, version=previo["version"])
            ruta_mover = f"/api/potreros/{asignado['id']}/ubicacion"
            check(
                tecnico.request(ruta_mover, "PUT", mover, tecnicocsrf)[0] == 403
                and operador.request(ruta_mover, "PUT", mover, operatorcsrf)[0] == 403
                and admin.request(ruta_mover, "PUT", mover, csrf)[0] == 204
                and admin.request(f"/api/potreros/{asignado['id']}")[1]["limitesGeoJson"] == geo
                and admin.request("/api/mapa/establecimientos")[1] == puntos_establecimientos,
                "Solo administración mueve un punto sin alterar el polígono ni el establecimiento",
            )
            check(
                operador.request("/api/campo")[0] == 200,
                "La pantalla de campo prepara solo datos autorizados",
            )
            check(otro.request(cuadernoRuta)[0] == 404, "La campaña operacional no se filtra a otra empresa")
            for path in [
                f"/campanas/{operativo['id']}/cuaderno",
                f"/empresas/{empresa}/usuarios",
                f"/empresas/{empresa}/informes",
                f"/empresas/{empresa}/historia",
                "/campo/",
                "/mapa/",
                "/campo/sw.js",
            ]:
                check(admin.request(path)[0] == 200, "Carga la pantalla o recurso: " + path)
            miembro = next(m for m in admin.request(miembros)[1] if m["email"] == cuenta["email"])
            baja = dict(
                cuenta,
                claveInicial="",
                version=miembro["version"],
                activa=False,
                motivo="Deshabilitar acceso de prueba",
            )
            check(
                admin.request(miembros, "POST", baja, csrf)[0] == 204,
                "Se deshabilita el acceso sin borrar la cuenta ni su trabajo",
            )
            check(
                operador.request(cuadernoRuta)[0] == 404,
                "Revocar el acceso se aplica también a una sesión ya iniciada",
            )
            check(
                admin.request(miembros, "POST", baja, csrf)[0] == 409,
                "Los permisos no se sobrescriben con una versión vieja",
            )
            check(admin.request("/Account/Register")[0] == 404, "No hay registro público de cuentas")
            check(
                admin.request("/Account/Logout", "POST", {}, csrf, form=True)[0] == 200
                and admin.request("/api/empresas")[0] == 401,
                "Salir elimina el acceso autenticado",
            )
            if api_process is not None:
                api_process.terminate()
                api_process.wait(timeout=8)
                status, portada, _ = tecnico.request(f"/establecimientos/{campo['id']}")
                check(
                    status == 200
                    and "No se pudieron cargar los potreros" in portada
                    and "Potrero 1" not in portada,
                    "Si la API se detiene, Blazor avisa sin mostrar potreros locales",
                )
            print(f"\n{count} comprobaciones HTTP correctas.", flush=True)
        except Exception:
            print(logpath.read_text(encoding="utf-8")[-6000:], file=sys.stderr)
            raise
        finally:
            for server in (api_process, process):
                if server is None:
                    continue
                server.terminate()
                try:
                    server.wait(timeout=8)
                except subprocess.TimeoutExpired:
                    server.kill()
                    server.wait()
