"""Ensayo del despliegue en una base PostgreSQL local, vacía y exclusiva de prueba.

Requiere Release publicado en SIGA_TEST_PUBLISH/{api,web}, una conexión
SIGA_TEST_POSTGRES de loopback con SSL Mode=VerifyFull y certificado TLS local
SIGA_TEST_HTTPS_CERT / SIGA_TEST_HTTPS_KEY / SIGA_TEST_HTTPS_CA.
No se conecta a Render, Supabase ni Google.
"""

import base64
import datetime
import html
import http.client
import http.cookiejar
import json
import os
import secrets
import ssl
import subprocess
import tempfile
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
from html.parser import HTMLParser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from uuid import uuid4
from zoneinfo import ZoneInfo


ROOT = Path(__file__).resolve().parents[1]
PUBLICA = "https://localhost:5240"
INTERNA = "http://127.0.0.1:5188"
PUERTO_WEB = 10000
ZONA = ZoneInfo("America/Montevideo")


class ProxyHttps(BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass

    def atender(self):
        cuerpo = self.rfile.read(int(self.headers.get("Content-Length", "0")))
        headers = {
            k: v
            for k, v in self.headers.items()
            if k.lower() not in ("connection", "accept-encoding", "x-forwarded-proto")
        }
        headers["X-Forwarded-Proto"] = "https"
        conexion = http.client.HTTPConnection("127.0.0.1", PUERTO_WEB, timeout=30)
        try:
            conexion.request(self.command, self.path, cuerpo or None, headers)
            respuesta = conexion.getresponse()
            contenido = respuesta.read()
            self.send_response(respuesta.status)
            for k, v in respuesta.getheaders():
                if k.lower() not in ("transfer-encoding", "connection", "content-length", "server", "date"):
                    self.send_header(k, v)
            self.send_header("Content-Length", str(len(contenido)))
            self.end_headers()
            self.wfile.write(contenido)
        finally:
            conexion.close()

    do_GET = atender
    do_POST = atender
    do_PUT = atender


class Formulario(HTMLParser):
    def __init__(self):
        super().__init__()
        self.valores = {}

    def handle_starttag(self, tag, attrs):
        datos = dict(attrs)
        if tag == "input" and datos.get("type") == "hidden" and datos.get("name"):
            self.valores[datos["name"]] = datos.get("value", "")


class Cliente:
    def __init__(self, ca):
        self.opener = urllib.request.build_opener(
            urllib.request.HTTPSHandler(context=ssl.create_default_context(cafile=ca)),
            urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()),
        )
        self.csrf = None
        self.bearer = None

    def pedir(self, ruta, metodo="GET", datos=None, estado=200, formulario=False):
        headers = {}
        if datos is not None:
            headers["Content-Type"] = "application/x-www-form-urlencoded" if formulario else "application/json"
            datos = (urllib.parse.urlencode(datos) if formulario else json.dumps(datos)).encode()
        if self.csrf:
            headers["X-CSRF-TOKEN"] = self.csrf
        if self.bearer:
            headers["Authorization"] = "Bearer " + self.bearer
        try:
            respuesta = self.opener.open(
                urllib.request.Request(PUBLICA + ruta, data=datos, headers=headers, method=metodo),
                timeout=30,
            )
        except urllib.error.HTTPError as error:
            respuesta = error
        with respuesta:
            contenido = respuesta.read()
            assert respuesta.status == estado, (ruta, respuesta.status, estado)
            tipo = respuesta.headers.get("Content-Type", "")
            if tipo.startswith("image/"):
                return contenido
            if "json" in tipo:
                return json.loads(contenido)
            return contenido.decode()

    def ingresar_web(self, correo, clave):
        formulario = Formulario()
        formulario.feed(self.pedir("/Account/Login"))
        formulario.valores.update({"Input.Email": correo, "Input.Password": clave})
        assert correo in self.pedir("/Account/Login", "POST", formulario.valores, formulario=True)
        self.csrf = self.pedir("/api/csrf")["token"]

    def ingresar_movil(self, correo, clave):
        self.bearer = self.pedir("/api/movil/sesion", "POST", {"email": correo, "password": clave})[
            "accessToken"
        ]


def esperar(url, proceso):
    for _ in range(140):
        if proceso.poll() is not None:
            raise RuntimeError("Un proceso de ensayo terminó antes de iniciar.")
        try:
            with urllib.request.urlopen(url, timeout=1) as respuesta:
                if respuesta.status == 200:
                    return
        except OSError:
            time.sleep(0.3)
    raise RuntimeError("No respondió el servicio de ensayo.")


def verificar():
    conexion = os.environ["SIGA_TEST_POSTGRES"]
    campos = dict(p.split("=", 1) for p in conexion.split(";") if "=" in p)
    assert campos.get("Host") == "127.0.0.1"
    assert campos.get("Database", "").startswith("siga_prueba_")
    assert campos.get("SSL Mode") == "VerifyFull"
    publicacion = Path(os.environ["SIGA_TEST_PUBLISH"]).resolve()
    cert, key, ca = (os.environ["SIGA_TEST_HTTPS_" + nombre] for nombre in ("CERT", "KEY", "CA"))
    claves = {rol: "Aa1!" + secrets.token_hex(18) for rol in ("Admin", "Tecnico", "Sur", "Operario")}
    clave_modelo = secrets.token_hex(24)
    env = {
        k: v
        for k, v in os.environ.items()
        if not k.lower().startswith(("siga__", "connectionstrings__", "gemini_", "google_api_key"))
    }
    env.update(
        ConnectionStrings__SigaPostgres=conexion,
        PORT=str(PUERTO_WEB),
        SIGA_APP_ROOT=str(publicacion),
        RENDER_EXTERNAL_HOSTNAME="localhost",
        ASPNETCORE_ENVIRONMENT="Production",
        Siga__Render="true",
        Siga__DemoPrivada="true",
        Siga__ApiUrl=INTERNA,
        AllowedHosts="localhost;127.0.0.1;[::1]",
        Siga__ExpoWebOrigin="http://127.0.0.1:5239",
    )
    env.update({f"Siga__Demo{rol}Password": clave for rol, clave in claves.items()})
    tls = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    tls.load_cert_chain(cert, key)
    proxy = ThreadingHTTPServer(("127.0.0.1", 5240), ProxyHttps)
    proxy.socket = tls.wrap_socket(proxy.socket, server_side=True)
    hilo = threading.Thread(target=proxy.serve_forever, daemon=True)
    hilo.start()
    procesos = []

    with tempfile.TemporaryDirectory(prefix="siga-render-preflight-") as temp:
        env["Siga__DatabasePath"] = str(Path(temp) / "sin-sqlite.db")
        with (Path(temp) / "servidores.log").open("w+", encoding="utf-8") as log:

            def iniciar(cmd, carpeta, extras=None):
                p = subprocess.Popen(cmd, cwd=carpeta, env={**env, **(extras or {})}, stdout=log, stderr=log)
                procesos.append(p)
                return p

            def detener(p):
                if p.poll() is None:
                    p.terminate()
                    p.wait(timeout=15)
                procesos.remove(p)

            def servicio():
                p = iniciar(["bash", str(ROOT / "scripts/start-render.sh")], ROOT)
                esperar(f"http://127.0.0.1:{PUERTO_WEB}/healthz", p)
                return p

            def simulador(modo):
                carpeta = ROOT / "tests/Siga.Checks"
                p = iniciar(
                    [
                        "dotnet",
                        str(carpeta / "bin/Debug/net10.0/Siga.Checks.dll"),
                        "--api-chat-simulada",
                        "--pruebas-gemini-online",
                        "--urls",
                        INTERNA,
                    ],
                    carpeta,
                    {"Siga__PruebasGemini": modo, "Siga__PruebasGeminiToken": clave_modelo},
                )
                esperar(INTERNA + "/healthz", p)
                return p

            try:
                invalido = iniciar(
                    ["dotnet", str(publicacion / "api/Siga.Api.dll"), "--urls", INTERNA],
                    publicacion / "api",
                    {"ConnectionStrings__SigaPostgres": conexion.replace("SSL Mode=VerifyFull", "SSL Mode=Require")},
                )
                assert invalido.wait(timeout=15) != 0
                detener(invalido)
                repetida = iniciar(
                    ["bash", str(ROOT / "scripts/start-render.sh")],
                    ROOT,
                    {"Siga__DemoOperarioPassword": claves["Admin"]},
                )
                assert repetida.wait(timeout=45) != 0
                detener(repetida)
                log.seek(0)
                errores = log.read()
                assert "SSL Mode=VerifyFull" in errores and "claves privadas distintas" in errores
                log.seek(0, os.SEEK_END)
                print("OK se rechaza TLS sin verificación y claves de presentación repetidas", flush=True)

                p = servicio()
                anonimo, admin, movil, otro = [Cliente(ca) for _ in range(4)]
                anonimo.pedir("/api/empresas", estado=401)
                anonimo.pedir(
                    "/api/movil/sesion", "POST",
                    {"email": "admin@siga.demo", "password": claves["Admin"]}, estado=401,
                )
                admin.ingresar_web("admin@siga.example", claves["Admin"])
                movil.ingresar_movil("operario@siga.example", claves["Operario"])
                otro.ingresar_movil("sur@siga.example", claves["Sur"])
                assert not admin.pedir("/api/chat/estado")["disponible"]
                print("OK arranque Production, HTTPS, cuentas privadas y Gemini apagado por defecto", flush=True)

                hoy = datetime.datetime.now(ZONA).date()
                ayer = hoy - datetime.timedelta(days=1)
                cid = admin.pedir(
                    "/api/potreros/1/campanas", "POST",
                    {"nombre": "Campaña ficticia de presentación", "cultivo": "Soja", "fechaInicio": ayer.isoformat()},
                    estado=201,
                )["id"]
                uid = movil.pedir("/api/movil/cuenta")["id"]
                tid = admin.pedir(
                    f"/api/campanas/{cid}/tareas", "POST",
                    {
                        "operacionId": str(uuid4()),
                        "tipo": "Recorrida de presentación",
                        "descripcion": "Revisar el cultivo de ejemplo",
                        "fechaPrevista": hoy.isoformat(),
                        "responsable": "Operario ficticio",
                        "asignadoUsuarioId": uid,
                    },
                )["id"]
                assert any(t["id"] == tid for t in movil.pedir("/api/movil/tareas/asignadas"))
                assert not otro.pedir("/api/movil/tareas/asignadas")
                assert any(t["id"] == tid for t in movil.pedir(f"/api/movil/campanas/{cid}/captura")["tareas"])
                foto = (ROOT / "docs/demo-ia/hoja-demo.png").read_bytes()
                descripcion = "Observación sintética de ensayo online"
                cuerpo = {
                    "operacionId": str(uuid4()),
                    "tipo": "Otra",
                    "descripcion": descripcion,
                    "fechaOcurrencia": ayer.isoformat() + "T15:00:00-03:00",
                    "latitud": -33.248,
                    "longitud": -57.962,
                    "fotos": [
                        {
                            "base64": base64.b64encode(foto).decode(),
                            "autorCaptura": "Operario ficticio",
                            "fechaCaptura": ayer.isoformat() + "T15:00:00-03:00",
                            "latitud": -33.248,
                            "longitud": -57.962,
                            "origenDatos": "Ilustración sintética de demo",
                        }
                    ],
                }
                ruta = f"/api/movil/campanas/{cid}/observaciones"
                oid = movil.pedir(ruta, "POST", cuerpo)["id"]
                assert movil.pedir(ruta, "POST", cuerpo)["id"] == oid
                cuaderno = admin.pedir(f"/api/campanas/{cid}/cuaderno")
                eventos = [e for e in cuaderno["eventos"] if e["descripcion"] == descripcion]
                assert len(eventos) == 1 and eventos[0]["id"] == oid
                assert eventos[0]["latitud"] == cuerpo["latitud"] and eventos[0]["longitud"] == cuerpo["longitud"]
                fid = eventos[0]["fotos"][0]["id"]
                assert admin.pedir(f"/api/fotos/{fid}") == foto
                assert descripcion in html.unescape(admin.pedir(f"/campanas/{cid}/cuaderno"))
                otro.pedir(f"/api/fotos/{fid}", estado=401)
                otro_web = Cliente(ca)
                otro_web.ingresar_web("sur@siga.example", claves["Sur"])
                otro_web.pedir(f"/api/fotos/{fid}", estado=404)
                print("OK una sola API HTTPS: tarea asignada al operario, foto y GPS sin duplicados", flush=True)
                detener(p)
                p = servicio()
                assert admin.pedir(f"/api/fotos/{fid}") == foto
                assert descripcion in html.unescape(admin.pedir(f"/campanas/{cid}/cuaderno"))
                assert any(t["id"] == tid for t in movil.pedir("/api/movil/tareas/asignadas"))
                assert movil.pedir(ruta, "POST", cuerpo)["id"] == oid
                print("OK reinicio del servicio: registro, bytes, sesión web y bearer persistentes", flush=True)
                detener(p)
                api = simulador("normal")
                web = iniciar(
                    ["dotnet", str(publicacion / "web/Siga.Web.dll"), "--urls", f"http://127.0.0.1:{PUERTO_WEB}"],
                    publicacion / "web",
                )
                esperar(f"http://127.0.0.1:{PUERTO_WEB}/healthz", web)
                consulta = {
                    "pregunta": "¿Qué observaciones hubo ayer entre las 14 y las 16 en el Potrero 1?",
                    "demoIA": True,
                }
                assert admin.pedir("/api/chat/estado")["disponible"]
                respuesta = admin.pedir("/api/chat/consulta", "POST", consulta)
                assert respuesta["modo"] == "gemini" and any(f["observacionId"] == oid for f in respuesta["fuentes"])
                assert movil.pedir("/api/chat/consulta", "POST", consulta)["modo"] == "gemini"
                print("OK Gemini simulado en Production con PostgreSQL: consultas web y móviles", flush=True)
                detener(api)
                for modo in (
                    "sin-demo-online", "sin-demo-privada", "sin-render", "sin-clave", "sin-confirmacion", "cuota", "falla"
                ):
                    api = simulador(modo)
                    respuesta = admin.pedir("/api/chat/consulta", "POST", consulta)
                    assert respuesta["modo"] == "reglas" and any(f["observacionId"] == oid for f in respuesta["fuentes"])
                    detener(api)
                    print(f"OK respaldo por reglas en Production: {modo}", flush=True)
                detener(web)
                assert not (Path(temp) / "sin-sqlite.db").exists()
                log.seek(0)
                registro = log.read()
                assert not any(c in registro for c in claves.values())
                assert clave_modelo not in registro and consulta["pregunta"] not in registro
                print("OK sin SQLite ni secretos o preguntas en logs", flush=True)
            except Exception:
                log.seek(0)
                registro = log.read()
                for secreto in (*claves.values(), campos.get("Password", ""), clave_modelo):
                    if secreto:
                        registro = registro.replace(secreto, "[oculto]")
                print(registro[-4000:], flush=True)
                raise
            finally:
                for p in reversed(procesos[:]):
                    detener(p)
                proxy.shutdown()
                proxy.server_close()


if __name__ == "__main__":
    verificar()
