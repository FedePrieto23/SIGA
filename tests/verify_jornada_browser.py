"""Regresión de primer clic sobre Expo web, con Chromium y una base SQLite temporal.

Requiere compilar Siga.Web (Debug) y exportar Expo web con
EXPO_PUBLIC_SIGA_API_URL=http://127.0.0.1:5238.
Instalar Playwright para Python y Chromium (o indicar SIGA_TEST_CHROMIUM).
"""

import datetime
import json
import os
import socket
import subprocess
import sys
import tempfile
import time
import urllib.request
from pathlib import Path
from uuid import uuid4
from zoneinfo import ZoneInfo

from playwright.sync_api import sync_playwright, expect

ROOT = Path(__file__).resolve().parents[1]
WEB = "http://127.0.0.1:5237"
API = "http://127.0.0.1:5238"
EXPO = "http://127.0.0.1:5239"
CORREO = "operario.navegador@prueba.local"
TRABAJO = "Jornada de prueba con el campo enfocado"


def esperar(url, proceso):
    for _ in range(120):
        if proceso.poll() is not None:
            raise RuntimeError(f"El proceso terminó antes de iniciar: {url}")
        try:
            with urllib.request.urlopen(url, timeout=1):
                return
        except OSError:
            time.sleep(0.25)
    raise RuntimeError(f"No respondió {url}")


def cola(page):
    return page.evaluate(
        """() => Object.keys(localStorage)
          .filter(k => k.startsWith('siga.campo.') && k.includes('.pendiente.'))
          .map(k => JSON.parse(localStorage.getItem(k)))"""
    )


def cola_campo(pagina):
    return pagina.evaluate("async () => (await import('/campo/campo-store.js')).listar()")


def probar_campo_y_avisos(browser, admin, pagina, post, usuario, cid, iniciar_api, servidor_api, hoy):
    correo_otro = "otro.operario@prueba.local"
    post(
        "/api/empresas/1/usuarios",
        {
            "email": correo_otro,
            "claveInicial": "Siga.Demo2026!",
            "rol": 2,
            "activa": True,
            "establecimientos": [1],
            "motivo": "Segundo operario de prueba",
        },
        204,
    )

    campo = admin.context.new_page()
    campo.on("pageerror", lambda e: print("Campo navegador:", e, flush=True))
    campo.on("console", lambda m: print("Campo consola:", m.text, flush=True) if m.type == "error" else None)
    campo.goto(WEB + "/campo/")
    expect(campo.locator("#work")).to_be_visible(timeout=15000)
    campo.locator("#campaign").select_option(str(cid))
    expect(campo.locator("#prepared")).to_contain_text("Pantalla disponible sin conexión")
    servidor_api.terminate()
    servidor_api.wait(timeout=10)

    def tarea_local(nombre, asignado):
        campo.locator("#tab-tarea").click()
        campo.locator('[name="taskType"]').fill(nombre)
        campo.locator('[name="taskDescription"]').fill("Instrucciones ficticias para " + nombre)
        campo.locator('[name="planned"]').fill(hoy.isoformat())
        campo.locator('[name="responsible"]').fill("Operario ficticio")
        campo.locator("#assigned").select_option(asignado)
        campo.locator("#save").click()
        expect(campo.locator("#message")).to_contain_text("Guardado en este dispositivo")

    tarea_local("Tarea local uno", usuario["usuarioId"])
    expect(campo.locator("#pending-count")).to_have_text("1 sin confirmar")
    tarea_local("Tarea local dos", "")
    expect(campo.locator("#pending-count")).to_have_text("2 sin confirmar")
    pendientes = cola_campo(campo)
    padre = next(o for o in pendientes if o["body"]["tipo"] == "Tarea local uno")
    campo.locator("#tab-jornada").click()
    campo.locator("#task").select_option("local:" + padre["id"])
    campo.locator('[name="day"]').fill(hoy.isoformat())
    campo.locator('[name="executor"]').fill("Operario ficticio")
    campo.locator('[name="workDone"]').fill("Jornada local dependiente de la tarea")
    campo.locator("#save").click()
    expect(campo.locator("#pending-count")).to_have_text("3 sin confirmar")
    antes = cola_campo(campo)
    assert len(antes) == 3 and all(o["estado"] == "pendiente" for o in antes)

    campo.locator("#sync").click()
    expect(campo.locator("#message")).to_contain_text("No se pudo conectar con la API")
    assert cola_campo(campo) == antes
    print("OK Campo: sin API conserva dos tareas y una jornada; explica que no pudo enviar", flush=True)

    servidor_api = iniciar_api()
    expect(campo.locator("#pending-count")).to_have_text("0 sin confirmar", timeout=30000)
    despues = cola_campo(campo)
    assert {o["id"] for o in despues} == {o["id"] for o in antes}
    assert all(o["estado"] == "enviado" and o["servidorId"] > 0 for o in despues)
    campo.locator("#sync").click()
    expect(campo.locator("#sync")).to_be_enabled()
    vista = admin.request.get(WEB + f"/api/campanas/{cid}/cuaderno").json()
    tareas = [t for t in vista["tareas"] if t["tipo"].startswith("Tarea local ")]
    assert len(tareas) == 2
    primera = next(t for t in tareas if t["tipo"] == "Tarea local uno")
    assert (
        len(primera["jornadas"]) == 1
        and primera["jornadas"][0]["trabajoRealizado"] == "Jornada local dependiente de la tarea"
    )
    print("OK Campo: sincroniza dos tareas y su jornada una sola vez; segundo envío no duplica", flush=True)

    ruta = "**/api/campanas/*/tareas"

    def sin_confirmacion(route):
        respuesta = route.fetch()
        assert respuesta.ok
        route.fulfill(status=200, content_type="application/json", body="{}")

    campo.route(ruta, sin_confirmacion)
    tarea_local("Tarea con respuesta incompleta", usuario["usuarioId"])
    incompleta = next(
        o for o in cola_campo(campo) if o["body"].get("tipo") == "Tarea con respuesta incompleta"
    )
    campo.locator("#sync").click()
    expect(campo.locator("#sync")).to_be_enabled()
    expect(campo.locator("#pending-count")).to_have_text("1 sin confirmar")
    retenida = next(o for o in cola_campo(campo) if o["id"] == incompleta["id"])
    assert retenida["estado"] == "pendiente" and retenida["error"]
    campo.unroute(ruta)
    expect(campo.locator("#pending-count")).to_have_text("0 sin confirmar", timeout=30000)
    tareas = admin.request.get(WEB + f"/api/campanas/{cid}/cuaderno").json()["tareas"]
    assert sum(t["tipo"] == "Tarea con respuesta incompleta" for t in tareas) == 1
    print(
        "OK Campo: respuesta sin identificador conserva el pendiente y recupera el recibo sin duplicar",
        flush=True,
    )

    rechazos = []

    def sin_permiso(route):
        rechazos.append(route.request.post_data_json["operacionId"])
        route.fulfill(
            status=403,
            content_type="application/json",
            body=json.dumps({"mensaje": "Permiso de prueba revocado"}),
        )

    campo.route(ruta, sin_permiso)
    tarea_local("Tarea con permiso revocado", usuario["usuarioId"])
    expect(campo.locator("#queue")).to_contain_text("Permiso de prueba revocado", timeout=10000)
    campo.wait_for_timeout(14000)
    retenida = next(o for o in cola_campo(campo) if o["body"].get("tipo") == "Tarea con permiso revocado")
    assert len(rechazos) == 1 and retenida["estado"] == "conflicto" and retenida["id"] == rechazos[0]
    campo.unroute(ruta)
    print("OK Campo: error de permisos retenido, sin reintentar en bucle", flush=True)

    otro = browser.new_page(viewport={"width": 390, "height": 844})
    otro.goto(EXPO)
    otro.get_by_label("Correo electrónico").fill(correo_otro)
    otro.get_by_label("Contraseña").fill("Siga.Demo2026!")
    for nombre in (
        "Ingresar",
        "Agro Norte · ejemplo",
        "La Esperanza",
        "Campañas de Potrero 1",
        "Preparar Soja navegador",
    ):
        otro.get_by_role("button", name=nombre, exact=True).click(timeout=15000)
    pagina.get_by_role("button", name="Actualizar tareas", exact=True).click()
    expect(pagina.get_by_role("button", name="Registrar jornada: Tarea local uno")).to_be_visible()
    expect(otro.get_by_role("button", name="Registrar jornada: Tarea local uno")).to_have_count(0)

    admin.goto(WEB + f"/campanas/{cid}/cuaderno")
    admin.get_by_role("button", name="+ Planificar tarea", exact=True).click()
    admin.get_by_label("Tipo de trabajo").fill("Tarea directa de cuaderno")
    admin.get_by_label("Instrucciones").fill("Revisar cultivo con la cuenta asignada")
    admin.get_by_label("Fecha prevista").fill(hoy.isoformat())
    admin.get_by_label("Responsable o empresa contratista").fill("Operario ficticio")
    admin.get_by_label("Cuenta que podrá registrar las jornadas").select_option(usuario["usuarioId"])
    admin.get_by_role("button", name="Guardar tarea", exact=True).click()
    expect(admin.get_by_text("Tarea guardada. La ejecución se registra en jornadas.")).to_be_visible()
    expect(pagina.get_by_text("Nueva tarea: Tarea directa de cuaderno", exact=True)).to_be_visible(
        timeout=25000
    )
    with otro.expect_response(
        lambda r: "/api/movil/tareas/asignadas" in r.url and r.ok, timeout=25000
    ) as respuesta:
        pass
    assert all(t["tipo"] != "Tarea directa de cuaderno" for t in respuesta.value.json())
    expect(otro.get_by_text("Nueva tarea: Tarea directa de cuaderno", exact=True)).to_have_count(0)

    for movil in (pagina, otro):
        movil.get_by_role("button", name="Actualizar tareas", exact=True).click()
        expect(movil.get_by_text("Tareas actualizadas.", exact=True)).to_be_visible()
    expect(pagina.get_by_role("button", name="Registrar jornada: Tarea directa de cuaderno")).to_be_visible()
    expect(otro.get_by_role("button", name="Registrar jornada: Tarea directa de cuaderno")).to_have_count(0)
    print("OK Cuaderno: tarea directa y aviso con app abierta, solo para operario asignado", flush=True)
    campo.close()
    otro.close()
    return servidor_api


def probar_mis_tareas(browser, admin, post, cid, iniciar_api, servidor_api, hoy):
    cuenta_a = "mis.tareas.a@prueba.local"
    cuenta_b = "mis.tareas.b@prueba.local"
    cuenta_vacia = "mis.tareas.vacia@prueba.local"
    for correo in (cuenta_a, cuenta_b, cuenta_vacia):
        post(
            "/api/empresas/1/usuarios",
            {
                "email": correo,
                "claveInicial": "Siga.Demo2026!",
                "rol": 2,
                "activa": True,
                "establecimientos": [1],
                "motivo": "Prueba de tareas asignadas",
            },
            204,
        )

    cuentas = {u["email"]: u["usuarioId"] for u in admin.request.get(WEB + "/api/empresas/1/usuarios").json()}
    otra_campana = post(
        "/api/potreros/2/campanas",
        {
            "nombre": "Maíz navegador",
            "cultivo": "Maíz",
            "fechaInicio": (hoy - datetime.timedelta(days=2)).isoformat(),
        },
        201,
    )["id"]

    def asignar(campana, tipo, descripcion, correo):
        return post(
            f"/api/campanas/{campana}/tareas",
            {
                "operacionId": str(uuid4()),
                "tipo": tipo,
                "descripcion": descripcion,
                "responsable": "Operario ficticio",
                "asignadoUsuarioId": cuentas[correo],
                "fechaPrevista": hoy.isoformat(),
            },
            200,
        )["id"]

    id_a = asignar(cid, "Revisar soja", "Instrucciones exclusivas de soja", cuenta_a)
    asignar(otra_campana, "Revisar maíz ajeno", "Instrucciones del otro operario", cuenta_b)

    def ingresar(correo):
        p = browser.new_context(viewport={"width": 390, "height": 844}).new_page()
        p.goto(EXPO)
        p.get_by_label("Correo electrónico").fill(correo)
        p.get_by_label("Contraseña").fill("Siga.Demo2026!")
        p.get_by_role("button", name="Ingresar", exact=True).click()
        return p

    a = ingresar(cuenta_a)
    b = ingresar(cuenta_b)
    vacia = ingresar(cuenta_vacia)
    expect(vacia.get_by_role("button", name="Tareas: 0", exact=True)).to_be_visible()
    vacia.get_by_role("button", name="Tareas: 0", exact=True).click()
    expect(vacia.get_by_text("No tenés tareas pendientes", exact=True)).to_be_visible()
    vacia.close()
    for p in (a, b):
        expect(p.get_by_role("button", name="Tareas: 1", exact=True)).to_be_visible(timeout=15000)
        expect(p.get_by_text("CAMPAÑA PREPARADA", exact=True)).to_have_count(0)

    id_maiz = asignar(otra_campana, "Revisar maíz", "Instrucciones exclusivas de maíz", cuenta_a)
    expect(a.get_by_role("button", name="Tareas: 2", exact=True)).to_be_visible(timeout=25000)
    expect(a.get_by_text("Nueva tarea: Revisar maíz", exact=True)).to_be_visible()
    expect(b.get_by_role("button", name="Tareas: 1", exact=True)).to_be_visible()
    expect(b.get_by_text("Nueva tarea: Revisar maíz", exact=True)).to_have_count(0)
    aviso = a.get_by_text("Nueva tarea: Revisar soja", exact=True).locator("..")
    aviso.get_by_role("button", name="Marcar como leído").click()
    expect(a.get_by_text("Nueva tarea: Revisar soja", exact=True)).to_have_count(0)
    expect(a.get_by_role("button", name="Tareas: 2", exact=True)).to_be_visible()

    b.context.route(API + "/**", lambda route: route.abort())
    b.reload()
    expect(b.get_by_role("button", name="Tareas: 1", exact=True)).to_be_visible()
    b.get_by_role("button", name="Tareas: 1", exact=True).click()
    expect(b.get_by_text("Última lista guardada · puede estar desactualizada.", exact=True)).to_be_visible()
    expect(b.get_by_role("button", name="Ver tarea: Revisar maíz ajeno", exact=True)).to_be_visible()
    expect(b.get_by_role("button", name="Ver tarea: Revisar soja", exact=True)).to_have_count(0)
    expect(b.get_by_role("button", name="Ver tarea: Revisar maíz", exact=True)).to_have_count(0)
    b.get_by_role("button", name="Ver tarea: Revisar maíz ajeno", exact=True).click()
    expect(b.get_by_text("Instrucciones del otro operario", exact=True)).to_be_visible()
    expect(b.get_by_role("button", name="Preparar tarea", exact=True)).to_be_visible()
    expect(b.get_by_label("Trabajo realizado")).to_have_count(0)
    b.context.unroute(API + "/**")
    b.get_by_role("button", name="Preparar tarea", exact=True).click()
    expect(b.get_by_label("Trabajo realizado")).to_be_visible()

    a.get_by_role("button", name="Ver tarea del aviso: Revisar maíz", exact=True).click()
    expect(a.get_by_role("heading", name="Detalle de tarea", exact=True)).to_be_visible()
    expect(a.get_by_text("Instrucciones exclusivas de maíz", exact=True)).to_be_visible()
    expect(a.get_by_text("Maíz navegador · Potrero 2", exact=True)).to_be_visible()
    a.get_by_label("Trabajo realizado").fill("Borrador de maíz que no debe borrarse")
    a.get_by_role("button", name="‹ Volver a mis tareas", exact=True).click()

    expect(a.get_by_role("button", name="Ver tarea: Revisar soja", exact=True)).to_be_visible()
    expect(a.get_by_role("button", name="Ver tarea: Revisar maíz", exact=True)).to_be_visible()
    expect(a.get_by_role("button", name="Ver tarea: Revisar maíz ajeno", exact=True)).to_have_count(0)
    expect(a.get_by_text("Fecha prevista: " + hoy.strftime("%d/%m/%Y"), exact=True)).to_have_count(2)
    a.get_by_role("button", name="Ver tarea: Revisar soja", exact=True).click()
    expect(a.get_by_text("Instrucciones exclusivas de soja", exact=True)).to_be_visible()
    expect(a.get_by_text("Soja navegador · Potrero 1", exact=True)).to_be_visible()
    a.get_by_label("Trabajo realizado").fill("Jornada soja para enviar al reconectar")

    servidor_api.terminate()
    servidor_api.wait(timeout=10)
    a.get_by_role("button", name="Guardar jornada", exact=True).click()
    a.wait_for_function("() => Object.keys(localStorage).some(k => k.includes('.pendiente.'))")
    pendiente = cola(a)[0]
    assert (
        pendiente["tareaId"] == id_a
        and pendiente["datos"]["trabajoRealizado"] == "Jornada soja para enviar al reconectar"
    )
    operacion = pendiente["datos"]["operacionId"]
    expect(a.get_by_text("No se puede conectar a SIGA · guardado sin conexión", exact=True)).to_be_visible()

    a.get_by_role("button", name="‹ Volver a mis tareas", exact=True).click()
    a.get_by_role("button", name="Actualizar mis tareas", exact=True).click()
    expect(a.get_by_text("Última lista guardada · puede estar desactualizada.", exact=True)).to_be_visible()
    assert cola(a)[0]["datos"]["operacionId"] == operacion
    a.get_by_role("button", name="Ver tarea: Revisar maíz", exact=True).click()
    expect(a.get_by_label("Trabajo realizado")).to_have_value("Borrador de maíz que no debe borrarse")
    a.get_by_role("button", name="Actualizar tareas", exact=True).click()
    expect(a.get_by_role("button", name="Actualizar tareas", exact=True)).to_be_enabled()
    expect(a.get_by_label("Trabajo realizado")).to_have_value("Borrador de maíz que no debe borrarse")
    assert cola(a)[0]["datos"]["operacionId"] == operacion

    a.reload()
    expect(a.get_by_text("Jornada soja para enviar al reconectar", exact=True)).to_be_visible(timeout=15000)
    a.get_by_role("button", name="‹ Volver al directorio", exact=True).click()
    expect(a.get_by_role("button", name="Tareas: 2", exact=True)).to_be_visible()
    a.get_by_role("button", name="Tareas: 2", exact=True).click()
    expect(a.get_by_text("Última lista guardada · puede estar desactualizada.", exact=True)).to_be_visible()
    expect(a.get_by_role("button", name="Ver tarea: Revisar soja", exact=True)).to_be_visible()
    assert cola(a)[0]["datos"]["operacionId"] == operacion
    print(
        "OK Mis tareas: contador global, asignación nueva, aviso leído, dos campañas, aislamiento y lista offline",
        flush=True,
    )

    servidor_api = iniciar_api()
    a.wait_for_function(
        "() => !Object.keys(localStorage).some(k => k.includes('.pendiente.'))", timeout=30000
    )
    vista = admin.request.get(WEB + f"/api/campanas/{cid}/cuaderno").json()
    jornadas = next(t for t in vista["tareas"] if t["id"] == id_a)["jornadas"]
    assert len(jornadas) == 1 and jornadas[0]["trabajoRealizado"] == "Jornada soja para enviar al reconectar"
    expect(a.get_by_text("Última lista guardada · puede estar desactualizada.", exact=True)).to_have_count(
        0, timeout=25000
    )
    print(
        "OK Expo: recupera API sin tocar ningún botón, confirma la jornada una sola vez y actualiza lista",
        flush=True,
    )

    a.get_by_role("button", name="Ver tarea: Revisar maíz", exact=True).click()
    intentos = []
    ruta = f"**/api/movil/tareas/{id_maiz}/jornadas"

    def datos_invalidos(route):
        intentos.append(route.request.post_data_json["operacionId"])
        route.fulfill(
            status=422,
            content_type="application/json",
            body=json.dumps({"mensaje": "Datos de prueba rechazados"}),
        )

    a.route(ruta, datos_invalidos)
    a.get_by_label("Trabajo realizado").fill("Jornada con datos rechazados por SIGA")
    a.get_by_role("button", name="Guardar jornada", exact=True).click()
    expect(a.get_by_text("Datos de prueba rechazados", exact=True)).to_be_visible()
    a.wait_for_timeout(14000)
    retenida = cola(a)
    assert (
        len(intentos) == 1 and len(retenida) == 1 and retenida[0]["revision"] == "Datos de prueba rechazados"
    )
    assert retenida[0]["datos"]["operacionId"] == intentos[0]
    print("OK Expo: error de datos retenido, sin reintentar en bucle", flush=True)
    a.close()
    b.close()
    return servidor_api


def verificar():
    for port in (5237, 5238, 5239):
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", port))
    web = ROOT / "src/Siga.Web"
    api = ROOT / "src/Siga.Api"
    dist = ROOT / "src/Siga.Mobile/dist"
    with tempfile.TemporaryDirectory(prefix="siga-jornada-browser-") as temp:
        env = {
            k: v for k, v in os.environ.items() if not k.lower().startswith(("siga__", "connectionstrings__"))
        }
        env.update(
            ASPNETCORE_ENVIRONMENT="Development",
            Siga__DemoData="true",
            Siga__DatabasePath=str(Path(temp) / "demo.db"),
            Siga__ApiUrl=API,
            Siga__ExpoWebOrigin=EXPO,
        )
        procesos = []
        with (Path(temp) / "servidores.log").open("w", encoding="utf-8") as log:

            def iniciar(cmd, cwd, salud):
                proceso = subprocess.Popen(cmd, cwd=cwd, env=env, stdout=log, stderr=log)
                procesos.append(proceso)
                esperar(salud, proceso)
                return proceso

            def iniciar_api():
                return iniciar(
                    ["dotnet", str(api / "bin/Debug/net10.0/Siga.Api.dll"), "--urls", API],
                    api,
                    API + "/healthz",
                )

            try:
                iniciar(
                    [
                        "dotnet",
                        str(web / "bin/Debug/net10.0/Siga.Web.dll"),
                        "--urls",
                        WEB,
                        "--contentRoot",
                        str(web),
                    ],
                    web,
                    WEB + "/healthz",
                )
                servidor_api = iniciar_api()
                iniciar(
                    [sys.executable, "-m", "http.server", "5239", "--bind", "127.0.0.1"],
                    dist,
                    EXPO,
                )
                with sync_playwright() as pw:
                    opciones = (
                        {"executable_path": os.environ["SIGA_TEST_CHROMIUM"]}
                        if os.environ.get("SIGA_TEST_CHROMIUM")
                        else {}
                    )
                    browser = pw.chromium.launch(**opciones)
                    admin = browser.new_context().new_page()
                    admin.goto(WEB + "/Account/Login")
                    admin.locator('input[name="Input.Email"]').fill("admin@siga.demo")
                    admin.locator('input[name="Input.Password"]').fill("Siga.Demo2026!")
                    admin.locator("button[type=submit]").click()
                    admin.wait_for_url(lambda url: "/Account/Login" not in url)
                    csrf = admin.request.get(WEB + "/api/csrf").json()["token"]
                    headers = {"X-CSRF-TOKEN": csrf}

                    def post(ruta, datos, status):
                        r = admin.request.post(WEB + ruta, headers=headers, data=datos)
                        assert r.status == status, (ruta, r.status, r.text())
                        return r.json() if r.status != 204 else None

                    hoy = datetime.datetime.now(ZoneInfo("America/Montevideo")).date()
                    campana = post(
                        "/api/potreros/1/campanas",
                        {
                            "nombre": "Soja navegador",
                            "cultivo": "Soja",
                            "fechaInicio": (hoy - datetime.timedelta(days=2)).isoformat(),
                        },
                        201,
                    )
                    post(
                        "/api/empresas/1/usuarios",
                        {
                            "email": CORREO,
                            "claveInicial": "Siga.Demo2026!",
                            "rol": 2,
                            "activa": True,
                            "establecimientos": [1],
                            "motivo": "Prueba de jornada en navegador",
                        },
                        204,
                    )
                    usuarios = admin.request.get(WEB + "/api/empresas/1/usuarios").json()
                    usuario = next(u for u in usuarios if u["email"] == CORREO)
                    cid = campana["id"]
                    tarea = post(
                        f"/api/campanas/{cid}/tareas",
                        {
                            "operacionId": str(uuid4()),
                            "tipo": "Recorrida",
                            "descripcion": "Revisar el cultivo",
                            "responsable": "Operario navegador",
                            "asignadoUsuarioId": usuario["usuarioId"],
                            "fechaPrevista": hoy.isoformat(),
                        },
                        200,
                    )
                    contexto = browser.new_context(viewport={"width": 390, "height": 844})
                    pagina = contexto.new_page()
                    pagina.goto(EXPO)
                    pagina.get_by_label("Correo electrónico").fill(CORREO)
                    pagina.get_by_label("Contraseña").fill("Siga.Demo2026!")

                    def boton(nombre):
                        return pagina.get_by_role("button", name=nombre, exact=True)

                    for nombre in (
                        "Ingresar",
                        "Agro Norte · ejemplo",
                        "La Esperanza",
                        "Campañas de Potrero 1",
                        "Preparar Soja navegador",
                    ):
                        boton(nombre).click(timeout=15000)
                    boton("Marcar como leído").click()
                    expect(boton("Registrar jornada: Recorrida")).to_be_enabled()

                    servidor_api.terminate()
                    servidor_api.wait(timeout=10)
                    boton("Registrar jornada: Recorrida").click()
                    campo = pagina.get_by_label("Trabajo realizado")
                    campo.fill(TRABAJO)
                    expect(campo).to_be_focused()
                    guardar = boton("Guardar jornada")
                    # Colocar Guardar en el borde inferior del área desplazable, donde
                    # reaparecer el chat entre pointerdown y pointerup roba el clic.
                    guardar.evaluate("(el) => el.scrollIntoView({block: 'end'})")
                    expect(campo).to_be_focused()
                    expect(boton("◌  Chat SIGA")).to_have_count(0)
                    assert cola(pagina) == [], "La cola debe empezar vacía"
                    caja = guardar.bounding_box()
                    assert caja is not None
                    x, y = caja["x"] + caja["width"] / 2, caja["y"] + caja["height"] / 2
                    pagina.mouse.move(x, y)
                    pagina.mouse.down()
                    pagina.wait_for_timeout(180)
                    durante = guardar.bounding_box()
                    pagina.mouse.up()
                    assert durante is not None and abs(durante["y"] - caja["y"]) < 1, (
                        "Guardar se desplazó al desenfocar",
                        caja,
                        durante,
                    )

                    # No alcanza que el texto siga visible: tiene que existir un registro duradero.
                    pagina.wait_for_function(
                        "() => Object.keys(localStorage).some(k => k.includes('.pendiente.'))",
                        timeout=5000,
                    )
                    pendientes = cola(pagina)
                    assert len(pendientes) == 1, pendientes
                    pendiente = pendientes[0]
                    assert pendiente["tareaId"] == tarea["id"]
                    assert pendiente["datos"]["trabajoRealizado"] == TRABAJO
                    operacion = pendiente["datos"]["operacionId"]
                    expect(pagina.get_by_text(TRABAJO, exact=True)).to_be_visible()
                    expect(campo).to_have_count(0)
                    expect(boton("Registrar jornada: Recorrida")).to_be_disabled()
                    print("OK primer clic con foco: una jornada persistida y formulario cerrado", flush=True)

                    pagina.reload()
                    expect(pagina.get_by_text(TRABAJO, exact=True)).to_be_visible(timeout=15000)
                    assert len(cola(pagina)) == 1 and cola(pagina)[0]["datos"]["operacionId"] == operacion
                    expect(boton("Registrar jornada: Recorrida")).to_be_disabled()
                    print("OK recarga offline: conserva el mismo pendiente", flush=True)

                    servidor_api = iniciar_api()
                    pagina.wait_for_function(
                        "() => !Object.keys(localStorage).some(k => k.includes('.pendiente.'))",
                        timeout=30000,
                    )
                    expect(
                        pagina.get_by_text("Enviado · pendiente sincronizado y confirmado por SIGA")
                    ).to_be_visible()
                    pagina.reload()
                    expect(pagina.get_by_text("Sin pendientes", exact=True)).to_be_visible(timeout=15000)
                    vista = admin.request.get(WEB + f"/api/campanas/{cid}/cuaderno")
                    assert vista.ok, vista.text()
                    jornadas = next(t for t in vista.json()["tareas"] if t["id"] == tarea["id"])["jornadas"]
                    assert len(jornadas) == 1 and jornadas[0]["trabajoRealizado"] == TRABAJO, jornadas
                    assert cola(pagina) == []
                    print("OK reconexión y segunda recarga: una sola jornada en SIGA, cola vacía", flush=True)
                    servidor_api = probar_campo_y_avisos(
                        browser, admin, pagina, post, usuario, cid, iniciar_api, servidor_api, hoy
                    )
                    probar_mis_tareas(browser, admin, post, cid, iniciar_api, servidor_api, hoy)
                    browser.close()
            except Exception:
                log.flush()
                print((Path(temp) / "servidores.log").read_text(encoding="utf-8")[-8000:], file=sys.stderr)
                raise
            finally:
                for proceso in reversed(procesos):
                    if proceso.poll() is None:
                        proceso.terminate()
                for proceso in reversed(procesos):
                    proceso.wait(timeout=10)


if __name__ == "__main__":
    verificar()
