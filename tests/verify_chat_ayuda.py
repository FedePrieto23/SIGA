"""Prueba web y Expo del asistente de lectura con un proveedor ficticio."""

import json
import os
import subprocess
import sys
import tempfile
import urllib.request
from pathlib import Path
from uuid import uuid4

from playwright.sync_api import expect, sync_playwright
from verify_cuaderno_browser import login, preparar
from verify_jornada_browser import API, EXPO, ROOT, WEB, esperar


AYUDA = "¿Cómo le asigno una tarea a un operario?"
COSTOS = "¿Dónde veo cuánto costó esta campaña?"
RESUMEN = "Resumime este potrero"
PENDIENTE = "¿Qué hay pendiente acá?"
AMBIGUA = "Resumime el Potrero 1"
VACIA = "¿Qué observaciones hubo hoy entre las 14 y las 16 en el Potrero 2?"
ENVIO = "¿Te llegó la observación inexistente SECRETISIMO?"
FUERA = "¿Quién ganó el mundial de fútbol?"


def boton(page, texto):
    return page.get_by_role("button", name=texto, exact=True)


def preguntar(page, pregunta, contiene, modo=None):
    page.get_by_label("Escribí tu pregunta").fill(pregunta)

    with page.expect_response(
        lambda r: "/api/chat/consulta" in r.url and r.request.method == "POST"
    ) as respuesta:
        boton(page, "Enviar").click()

    r = respuesta.value
    assert r.status == 200, r.status
    data = r.json()
    assert contiene in data["texto"], (pregunta, data)

    if modo is not None:
        assert data["modo"] == modo, (pregunta, data)

    expect(page.get_by_text(data["texto"], exact=True).last).to_be_visible(timeout=15000)
    return data


def login_movil(browser, email):
    page = browser.new_context(
        viewport={"width": 390, "height": 844}, is_mobile=True, has_touch=True
    ).new_page()
    page.goto(EXPO)
    page.get_by_label("Correo electrónico").fill(email)
    page.get_by_label("Contraseña").fill("Siga.Demo2026!")
    boton(page, "Ingresar").click()
    return page


def prueba_consultas(page, cid, foto_id, tid, web):
    ayuda = preguntar(page, AYUDA, "Planificar tarea", "gemini")
    assert "Cuenta que podrá registrar las jornadas" in ayuda["texto"]
    assert ayuda["fuentes"][0]["campanaId"] == cid
    r1 = preguntar(page, RESUMEN, "Campañas: 2", "gemini")
    r2 = preguntar(page, PENDIENTE, "Campañas: 2", "gemini")
    assert r1["texto"] == r2["texto"] and r1["fuentes"] == r2["fuentes"]
    assert "3. Observaciones activas: 2" in r1["texto"]
    assert len([f for f in r1["fuentes"] if f["tareaId"]]) == 3
    assert len([f for f in r1["fuentes"] if f["observacionId"]]) == 2
    assert all("Ombú" not in f["detalle"] for f in r1["fuentes"])
    assert any(f["observacionId"] == foto_id for f in r1["fuentes"])
    assert any(f["tareaId"] == tid for f in r1["fuentes"])

    costo = preguntar(page, COSTOS, "Costos de Campaña filtros", "gemini")
    assert "USD 60" in costo["texto"] and "UYU 120" in costo["texto"]
    assert costo["fuentes"][0]["ruta"].endswith("?seccion=costos")

    if web:
        page.get_by_role("link", name="Ver costos ↗", exact=True).last.click()
        expect(page.get_by_role("button", name="Costos", exact=True)).to_have_attribute(
            "aria-pressed", "true"
        )
        expect(page.get_by_label("Chat de SIGA")).to_be_visible()
        page.locator(f'.siga-chat-fuente a[href*="tarea={tid}"]').last.click()
        expect(page.locator("#cuaderno-tarea")).to_have_value(str(tid))
        expect(page.get_by_text(RESUMEN, exact=True)).to_be_visible()
    else:
        boton(page, "Ver costos").last.click()
        expect(page.get_by_text("Costos: USD 60", exact=False).last).to_be_visible()
        boton(page, "Ver tarea").first.click()
        expect(page.get_by_text("Trabajo de filtros", exact=False).last).to_be_visible()

    ambigua = preguntar(page, AMBIGUA, "Hay más de un potrero con ese nombre", "gemini")
    assert not ambigua["fuentes"] and "La Esperanza" in ambigua["texto"] and "El Ombú" in ambigua["texto"]
    vacia = preguntar(page, VACIA, "no encontré observaciones que coincidan")
    assert not vacia["fuentes"] and "No puedo confirmar" not in vacia["texto"]
    envio = preguntar(page, ENVIO, "No puedo confirmar ese envío", "reglas")
    assert not envio["fuentes"]
    preguntar(page, FUERA, "No tengo una respuesta verificada", "reglas")
    preguntar(page, "¿Cómo funciona el trabajo en SIGA?", "Planificar tarea", "gemini")
    print(
        "OK "
        + ("web" if web else "Expo")
        + ": ayuda, dos resúmenes iguales, enlaces, costos, ambigüedad, franja vacía y envío concreto",
        flush=True,
    )


def verificar():
    with tempfile.TemporaryDirectory(prefix="siga-chat-ayuda-") as temp:
        base = Path(temp) / "siga-demo-ia.db"
        env = {
            k: v
            for k, v in os.environ.items()
            if not k.lower().startswith(("siga__", "connectionstrings__", "gemini_", "google_api_key"))
        }
        env.update(
            ASPNETCORE_ENVIRONMENT="Development",
            Siga__DemoData="true",
            Siga__DatabasePath=str(base),
            Siga__ApiUrl=API,
            Siga__ExpoWebOrigin=EXPO,
        )
        procesos = []
        logpath = Path(temp) / "servidores.log"

        with logpath.open("w", encoding="utf-8") as log:

            def iniciar(proyecto, url, modo=None):
                carpeta = ROOT / ("tests/" if proyecto == "Siga.Checks" else "src/") / proyecto
                args = ["dotnet", str(carpeta / f"bin/Debug/net10.0/{proyecto}.dll"), "--urls", url]
                opciones = env.copy()

                if modo:
                    args.append("--api-chat-simulada")
                    opciones["Siga__PruebasGemini"] = modo

                proc = subprocess.Popen(args, cwd=carpeta, env=opciones, stdout=log, stderr=log)
                procesos.append(proc)
                esperar(url + "/healthz", proc)
                return proc

            def cambiar_api(anterior, modo):
                anterior.terminate()
                anterior.wait(timeout=10)
                procesos.remove(anterior)
                return iniciar("Siga.Checks", API, modo)

            def contador():
                with urllib.request.urlopen(API + "/__pruebas/llamadas") as r:
                    return json.load(r)

            try:
                api = iniciar("Siga.Checks", API, "normal")
                iniciar("Siga.Web", WEB)
                expo = subprocess.Popen(
                    [sys.executable, "-m", "http.server", "5239", "--bind", "127.0.0.1"],
                    cwd=ROOT / "src/Siga.Mobile/dist",
                    stdout=log,
                    stderr=log,
                )
                procesos.append(expo)
                esperar(EXPO, expo)

                with sync_playwright() as pw:
                    opciones = (
                        {"executable_path": os.environ["SIGA_TEST_CHROMIUM"]}
                        if os.environ.get("SIGA_TEST_CHROMIUM")
                        else {}
                    )
                    browser = pw.chromium.launch(**opciones)
                    admin = login(browser, "admin@siga.demo")
                    cid, _, _, _, oid, _, _, tid, _, _, hoy, post = preparar(admin)
                    duplicado = post(
                        "/api/establecimientos/2/potreros",
                        {"nombre": "Potrero 1", "superficieHectareas": 11, "referenciaLimites": "Demo"},
                        201,
                    )["id"]
                    post(
                        f"/api/potreros/{duplicado}/campanas",
                        {"nombre": "Campaña SECRETISIMO", "cultivo": "Demo", "fechaInicio": hoy.isoformat()},
                        201,
                    )
                    tarea_no_asignada = post(
                        f"/api/campanas/{cid}/tareas",
                        {
                            "operacionId": str(uuid4()),
                            "tipo": "Tarea privada de administración",
                            "descripcion": "Sin asignar",
                            "fechaPrevista": hoy.isoformat(),
                            "responsable": "Demo",
                        },
                    )["id"]

                    cuerpo = admin.request.get(WEB + f"/campanas/{cid}/cuaderno").text()
                    assert "Cargando chat" in cuerpo
                    web = admin.context.new_page()
                    web.goto(WEB + f"/campanas/{cid}/cuaderno")
                    boton(web, "Chat SIGA").click()
                    expect(web.get_by_label("Chat de SIGA")).to_be_visible()
                    web.get_by_label("Consulta ficticia · usar Gemini").check()
                    print("OK primer clic habilitado tras abrir una pestaña nueva", flush=True)
                    prueba_consultas(web, cid, oid, tid, True)

                    assert contador()["llamadas"] == contador()["validas"] and contador()["fotos"] == 0
                    inicio = admin.context.new_page()
                    inicio.goto(WEB)
                    boton(inicio, "Chat SIGA").click()
                    r = preguntar(inicio, RESUMEN, "¿Cuál potrero querés consultar?")
                    assert not r["fuentes"]
                    inicio.get_by_text("Filtros y atajos", exact=True).click()
                    inicio.locator("#chat-potrero").select_option("1")
                    preguntar(inicio, RESUMEN, "Campañas: 2")
                    preguntar(inicio, AMBIGUA, "Campañas: 2")

                    sur = login(browser, "sur@siga.demo")
                    boton(sur, "Chat SIGA").click()
                    r = preguntar(sur, AMBIGUA, "No encontré ese potrero en tus accesos")
                    assert not r["fuentes"]
                    assert sur.request.get(WEB + f"/api/chat/campanas/{cid}").status == 404
                    assert sur.request.get(WEB + f"/api/chat/tareas/{cid}/{tid}").status == 404
                    tecnico = login(browser, "operario.cuaderno@prueba.local")
                    tecnico.goto(WEB + f"/campanas/{cid}/cuaderno")
                    boton(tecnico, "Chat SIGA").click()
                    r = preguntar(tecnico, RESUMEN, "2. Observaciones activas: 2")
                    assert len([f for f in r["fuentes"] if f["tareaId"]]) == 2
                    r = preguntar(tecnico, COSTOS, "Tu cuenta no tiene permiso para consultar costos")
                    assert "USD 60" not in r["texto"] and not any(
                        "seccion=costos" in f["ruta"] for f in r["fuentes"]
                    )
                    assert (
                        tecnico.request.get(WEB + f"/api/chat/tareas/{cid}/{tarea_no_asignada}").status == 404
                    )
                    print("OK web: sin contexto, selector opcional y cuentas sin permiso", flush=True)

                    api = cambiar_api(api, "normal")
                    movil = login_movil(browser, "admin@siga.demo")
                    for nombre in (
                        "Agro Norte · ejemplo",
                        "La Esperanza",
                        "Campañas de Potrero 1",
                        "Preparar Campaña filtros",
                    ):
                        boton(movil, nombre).click(timeout=15000)
                    boton(movil, "◌  Chat SIGA").click()
                    boton(movil, "Consulta ficticia · usar Gemini").click()
                    prueba_consultas(movil, cid, oid, tid, False)
                    assert contador()["llamadas"] == contador()["validas"] and contador()["fotos"] == 0

                    movil_sur = login_movil(browser, "sur@siga.demo")
                    boton(movil_sur, "◌  Chat SIGA").click()
                    r = preguntar(movil_sur, AMBIGUA, "No encontré ese potrero en tus accesos")
                    assert not r["fuentes"]
                    r = preguntar(movil_sur, RESUMEN, "¿Cuál potrero querés consultar?")
                    assert not r["fuentes"]
                    print("OK Expo: sin contexto y otra cuenta sin permiso", flush=True)

                    api = cambiar_api(api, "falla")
                    for pagina in (web, movil):
                        preguntar(pagina, AYUDA, "Planificar tarea", "reglas")
                        preguntar(pagina, RESUMEN, "Campañas: 2", "reglas")
                    assert contador()["llamadas"] == 4
                    print("OK ambos clientes conservan ayuda y resumen cuando Gemini no responde", flush=True)
                    browser.close()

                log.flush()
                registrado = logpath.read_text(encoding="utf-8")
                assert ENVIO not in registrado and "clave-ficticia-solo-prueba" not in registrado
                print("OK no quedan preguntas ni clave en logs", flush=True)
            finally:
                for p in reversed(procesos):
                    p.terminate()
                    p.wait(timeout=10)


if __name__ == "__main__":
    verificar()
