"""Regresión de edición, presentación de observaciones y espacio de chat."""

import base64
import datetime
import os
import subprocess
import tempfile
from pathlib import Path
from uuid import uuid4
from zoneinfo import ZoneInfo

from playwright.sync_api import expect, sync_playwright
from verify_cuaderno_browser import login, preparar
from verify_chat_ayuda import preguntar
from verify_jornada_browser import API, ROOT, WEB, esperar


def boton(page, texto):
    return page.get_by_role("button", name=texto, exact=True)


def ficha(page):
    respuesta = page.request.get(WEB + "/api/establecimientos/1/ficha")
    assert respuesta.ok
    return respuesta.json()


def editar(page, accion, nombre):
    accion.click()
    titulo = page.get_by_role("heading", name="Editar potrero", exact=True)
    expect(titulo).to_be_in_viewport()
    expect(titulo).to_be_focused()
    expect(page.get_by_label("Nombre", exact=True)).to_have_value(nombre)


def probar_edicion(browser, admin):
    admin.set_viewport_size({"width": 1280, "height": 520})
    admin.goto(WEB + "/establecimientos/1")
    originales = ficha(admin)
    potrero = next(p for p in originales["potreros"] if p["nombre"] == "Potrero 2")

    boton(admin, "Seleccionar Potrero 2").click()
    editar(admin, boton(admin, "Editar ficha ↗"), potrero["nombre"])
    boton(admin, "Cancelar").click()

    admin.get_by_role("link", name="Recorrer sus campañas ↗").click()
    admin.wait_for_url("**/campanas")
    admin.go_back()
    expect(boton(admin, "Vista lista")).to_be_enabled()
    boton(admin, "Vista lista").click()
    fila = admin.get_by_role("row").filter(has=admin.get_by_text("Potrero 2", exact=True))
    editar(admin, fila.get_by_role("button", name="Editar ficha"), potrero["nombre"])
    admin.get_by_label("Referencia de los límites").fill("Alambrado actualizado de demo")
    admin.get_by_label("Motivo de la corrección").fill("Verificación de edición desde la lista")
    boton(admin, "Guardar potrero").click()
    expect(admin.get_by_text("Potrero guardado.", exact=True)).to_be_visible()
    admin.reload()
    boton(admin, "Seleccionar Potrero 2").click()
    expect(admin.get_by_label("Ficha del potrero seleccionado")).to_contain_text("Alambrado actualizado de demo")

    actual = ficha(admin)
    cambiado = next(p for p in actual["potreros"] if p["id"] == potrero["id"])
    assert cambiado["referenciaLimites"] == "Alambrado actualizado de demo"
    assert cambiado["version"] != potrero["version"]
    assert all(
        cambiado[k] == potrero[k]
        for k in ("nombre", "superficieHectareas", "latitud", "longitud", "limitesGeoJson")
    )
    assert actual["establecimiento"] == originales["establecimiento"]
    assert [p for p in actual["potreros"] if p["id"] != potrero["id"]] == [
        p for p in originales["potreros"] if p["id"] != potrero["id"]
    ]
    auditoria = admin.request.get(WEB + "/api/empresas/1/historia").json()
    assert any(
        a["accion"] == "Edición" and "Alambrado actualizado de demo" in a["despuesJson"] for a in auditoria
    )
    print("OK edición visual y lista al volver con Atrás: foco, guardado, recarga, auditoría y geometría intacta")

    nueva = admin.context.new_page()
    nueva.add_init_script(
        """window.sigaPruebaSockets = [];
        const Original = window.WebSocket;
        window.WebSocket = class extends Original {
            constructor(...args) {
                super(...args);
                window.sigaPruebaSockets.push(this);
            }
        };"""
    )
    retenidas = []

    def retener(route):
        retenidas.append(route)

    nueva.route("**/_blazor/negotiate*", retener)
    nueva.goto(WEB + "/establecimientos/1", wait_until="domcontentloaded")
    accion = boton(nueva, "Editar ficha ↗")
    expect(accion).to_be_disabled()
    expect(nueva.get_by_text("Preparando las acciones del potrero…")).to_be_visible()
    nueva.wait_for_timeout(300)
    assert retenidas
    for ruta in retenidas:
        ruta.continue_()
    nueva.unroute("**/_blazor/negotiate*", retener)
    expect(accion).to_be_enabled()
    editar(nueva, accion, "Potrero 1")
    print("OK durante prerender no hay clic engañoso; el primer clic habilitado abre la ficha")
    boton(nueva, "Cancelar").click()
    cantidad = nueva.evaluate("window.sigaPruebaSockets.length")
    nueva.evaluate(
        """() => window.sigaPruebaSockets.find(s => s.readyState === 1).close(4000, 'Ensayo local')"""
    )
    nueva.wait_for_function(
        """cantidad => window.sigaPruebaSockets.length > cantidad &&
            window.sigaPruebaSockets.some(s => s.readyState === 1)""",
        arg=cantidad,
        timeout=30000,
    )
    expect(nueva.locator("#components-reconnect-modal")).not_to_be_visible(timeout=30000)
    editar(nueva, accion, "Potrero 1")
    print("OK primer clic real después de una desconexión WebSocket y reconexión controladas")
    nueva.close()

    for correo in ("tecnico@siga.demo", "operario.cuaderno@prueba.local"):
        consulta = login(browser, correo)
        consulta.goto(WEB + "/establecimientos/1")
        expect(boton(consulta, "Vista lista")).to_be_enabled()
        expect(boton(consulta, "Editar ficha ↗")).to_have_count(0)
        expect(boton(consulta, "+ Nuevo potrero")).to_have_count(0)
        boton(consulta, "Vista lista").click()
        expect(boton(consulta, "Editar ficha")).to_have_count(0)

        csrf = consulta.request.get(WEB + "/api/csrf").json()["token"]
        respuesta = consulta.request.put(
            WEB + f"/api/establecimientos/1/potreros/{potrero['id']}",
            headers={"X-CSRF-TOKEN": csrf},
            data={**cambiado, "referenciaLimites": "Intento ajeno", "motivo": "Ensayo de permisos"},
        )
        assert respuesta.status == 403, respuesta.status
        consulta.close()
    assert ficha(admin) == actual
    print("OK técnico y operario no editan ni desde la interfaz ni por HTTP")


def probar_observaciones(admin, datos):
    cid, _, _, _, _, _, _, _, _, _, hoy, post = datos
    ayer = hoy - datetime.timedelta(days=1)
    original = (ROOT / "docs/demo-ia/hoja-demo.png").read_bytes()
    evento = post(
        f"/api/campanas/{cid}/eventos",
        {
            "operacionId": str(uuid4()),
            "tipo": "Estado del cultivo",
            "descripcion": "Observación ficticia con una fotografía de prueba",
            "fechaOcurrencia": ayer.isoformat() + "T23:30:00-03:00",
            "latitud": -33.248321,
            "longitud": -57.962123,
            "fotos": [
                {
                    "base64": base64.b64encode(original).decode(),
                    "autorCaptura": "Autora de captura ficticia",
                    "fechaCaptura": ayer.isoformat() + "T23:29:00-03:00",
                    "latitud": -33.24832,
                    "longitud": -57.96212,
                    "origenDatos": "Evidencia sintética de demo",
                }
            ],
        },
    )
    ruta = f"/api/campanas/{cid}/cuaderno"
    antes = admin.request.get(WEB + ruta).json()
    e = next(e for e in antes["eventos"] if e["id"] == evento["id"])
    foto = e["fotos"][0]
    admin.goto(WEB + f"/campanas/{cid}/cuaderno")
    tarjeta = admin.locator(f"#observacion-{e['id']}")
    expect(tarjeta.get_by_text(e["descripcion"], exact=True)).to_be_visible()
    expect(tarjeta.locator(".badge")).to_have_text("Activa")
    expect(tarjeta.get_by_text("Registrada", exact=True)).to_be_visible()
    expect(tarjeta.get_by_text("Recibida por SIGA", exact=True)).to_be_visible()
    expect(tarjeta.locator(".registro-fechas time").first).to_have_text(f"{ayer:%d/%m/%Y} 23:30:00 (Uruguay)")
    recepcion = datetime.datetime.fromisoformat(e["fechaRecepcionUtc"]).replace(
        tzinfo=datetime.timezone.utc
    ).astimezone(ZoneInfo("America/Montevideo"))
    expect(tarjeta.locator(".registro-fechas time").last).to_have_text(f"{recepcion:%d/%m/%Y %H:%M:%S} (Uruguay)")
    expect(tarjeta.get_by_role("link", name="Ver en el mapa ↗")).to_be_visible()
    detalles = tarjeta.locator(".observacion-detalles")
    expect(detalles.locator("dl").first).not_to_be_visible()
    assert "UTC" not in tarjeta.inner_text()
    assert e["autor"] not in tarjeta.inner_text()
    assert str(e["latitud"]) not in tarjeta.inner_text()
    expect(tarjeta.locator(".photo-gallery img")).to_be_visible()

    with admin.expect_popup() as popup:
        tarjeta.get_by_role("link", name="Ampliar foto ↗", exact=False).click()
    ampliada = popup.value
    ampliada.wait_for_load_state()
    assert ampliada.url.endswith(f"/api/fotos/{foto['id']}")
    assert admin.request.get(ampliada.url).body() == original
    ampliada.close()

    for ancho in (390, 1280):
        admin.set_viewport_size({"width": ancho, "height": 780})
        expect(detalles.locator("dl").first).not_to_be_visible()
        detalles.locator("summary").click()
        expect(detalles.locator(":scope > dl").get_by_text(e["autor"], exact=True)).to_be_visible()
        expect(detalles.get_by_text(f"{e['latitud']}, {e['longitud']}", exact=True)).to_be_visible()
        expect(detalles.get_by_text(foto["autorCaptura"], exact=True)).to_be_visible()
        expect(detalles.get_by_text(f"{foto['latitud']}, {foto['longitud']}", exact=True)).to_be_visible()
        expect(detalles.get_by_text(foto["origenDatos"], exact=True)).to_be_visible()
        expect(detalles.get_by_text("Recepción original (UTC)", exact=True)).to_be_visible()
        detalles.locator("summary").click()
        expect(detalles.locator("dl").first).not_to_be_visible()
        assert tarjeta.evaluate("(e) => e.getBoundingClientRect().right <= innerWidth + 1")
    assert admin.request.get(WEB + ruta).json() == antes
    print("OK observación: metadatos plegados, dos horas, mapa, foto ampliada original, datos intactos")


def probar_chat(admin, cid):
    admin.set_viewport_size({"width": 1280, "height": 520})
    admin.goto(WEB + f"/campanas/{cid}/cuaderno")
    boton(admin, "Chat SIGA").click()
    panel = admin.get_by_label("Chat de SIGA")
    historial = panel.get_by_role("log")
    opciones = panel.locator(".siga-chat-opciones")
    estado = panel.locator(".siga-chat-estado")
    entrada = panel.get_by_label("Escribí tu pregunta")
    expect(estado).to_contain_text("Gemini desactivado")
    expect(panel.locator("#chat-potrero")).not_to_be_visible()
    expect(panel.locator(".siga-chat-sugerencias")).not_to_be_visible()

    for consulta in (
        "¿Cómo le asigno una tarea a un operario?",
        "¿Dónde veo cuánto costó esta campaña?",
        "Resumime este potrero",
    ):
        preguntar(admin, consulta, "", "reglas")

    expect(historial.locator(".siga-chat-pregunta")).to_have_count(3)
    admin.wait_for_function(
        """() => {
            const e = document.querySelector('.siga-chat-mensajes');
            return Math.abs(e.scrollHeight - e.clientHeight - e.scrollTop) <= 2;
        }"""
    )
    for ancho, alto in ((1280, 520), (1366, 600), (390, 460)):
        admin.set_viewport_size({"width": ancho, "height": alto})
        expect(entrada).to_be_in_viewport()
        expect(panel.get_by_role("button", name="Enviar")).to_be_in_viewport()
        proporcion = historial.bounding_box()["height"] / panel.bounding_box()["height"]
        print("Espacio del historial", ancho, alto, round(proporcion * 100), "%", flush=True)
        assert proporcion > 0.5, panel.evaluate(
            "(e) => [...e.children].map(c => [c.className, c.getBoundingClientRect().height])"
        )
        assert historial.evaluate("(e) => e.scrollHeight > e.clientHeight")
        historial.evaluate("(e) => e.scrollTop = 0")
        expect(historial.locator(".siga-chat-respuesta").first).to_be_in_viewport()
        historial.evaluate("(e) => e.scrollTop = e.scrollHeight")
        assert historial.evaluate("(e) => Math.abs(e.scrollHeight - e.clientHeight - e.scrollTop) <= 2")
        expect(entrada).to_be_in_viewport()

    opciones.locator("summary").click()
    expect(panel.locator("#chat-potrero")).to_be_visible()
    expect(panel.locator(".siga-chat-sugerencias")).to_be_visible()
    opciones.locator("summary").click()
    expect(panel.locator("#chat-potrero")).not_to_be_visible()
    admin.reload()
    expect(admin.get_by_label("Chat de SIGA")).to_be_visible()
    expect(historial.locator(".siga-chat-pregunta")).to_have_count(3)
    expect(panel.locator("#chat-potrero")).not_to_be_visible()
    print("OK chat a 520/600/460 px de alto: conversación > 50 %, entrada fija, historial y reglas")


def verificar():
    with tempfile.TemporaryDirectory(prefix="siga-pulido-") as temp:
        env = {k: v for k, v in os.environ.items() if not k.lower().startswith(("siga__", "connectionstrings__"))}
        env.update(
            ASPNETCORE_ENVIRONMENT="Development",
            Siga__DemoData="true",
            Siga__DatabasePath=str(Path(temp) / "demo.db"),
            Siga__ApiUrl=API,
        )
        procesos = []
        with (Path(temp) / "servidores.log").open("w") as log:
            try:
                for proyecto, url in (("Siga.Api", API), ("Siga.Web", WEB)):
                    carpeta = ROOT / "src" / proyecto
                    proceso = subprocess.Popen(
                        ["dotnet", str(carpeta / f"bin/Debug/net10.0/{proyecto}.dll"), "--urls", url],
                        cwd=carpeta,
                        env=env,
                        stdout=log,
                        stderr=log,
                    )
                    procesos.append(proceso)
                    esperar(url + "/healthz", proceso)
                with sync_playwright() as pw:
                    opciones = (
                        {"executable_path": os.environ["SIGA_TEST_CHROMIUM"]}
                        if os.environ.get("SIGA_TEST_CHROMIUM")
                        else {}
                    )
                    browser = pw.chromium.launch(**opciones)
                    admin = login(browser, "admin@siga.demo")
                    datos = preparar(admin)
                    probar_edicion(browser, admin)
                    probar_observaciones(admin, datos)
                    probar_chat(admin, datos[0])
                    browser.close()
            finally:
                for proceso in reversed(procesos):
                    proceso.terminate()
                    proceso.wait(timeout=10)


if __name__ == "__main__":
    verificar()
