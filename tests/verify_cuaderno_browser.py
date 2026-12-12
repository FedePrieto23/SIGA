"""Prueba del Cuaderno y sus filtros con una base de demo temporal."""

import datetime
import os
import subprocess
import tempfile
from pathlib import Path
from uuid import uuid4
from zoneinfo import ZoneInfo

from playwright.sync_api import expect, sync_playwright
from verify_jornada_browser import ROOT, WEB, API, esperar


ZONA = ZoneInfo("America/Montevideo")
FOTO = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl6jEAAAAAASUVORK5CYII="


def login(browser, email):
    page = browser.new_context().new_page()
    page.goto(WEB + "/Account/Login")
    page.locator('input[name="Input.Email"]').fill(email)
    page.locator('input[name="Input.Password"]').fill("Siga.Demo2026!")
    page.locator("button[type=submit]").click()
    page.wait_for_url(lambda url: "/Account/Login" not in url)
    return page


def preparar(admin):
    csrf = admin.request.get(WEB + "/api/csrf").json()["token"]

    def get(ruta):
        respuesta = admin.request.get(WEB + ruta)
        assert respuesta.ok, (ruta, respuesta.status)
        return respuesta.json()

    def post(ruta, datos, estado=200):
        respuesta = admin.request.post(WEB + ruta, headers={"X-CSRF-TOKEN": csrf}, data=datos)
        assert respuesta.status == estado, (ruta, respuesta.status, respuesta.text())
        return respuesta.json() if estado != 204 else None

    hoy = datetime.datetime.now(ZONA).date()
    ayer = hoy - datetime.timedelta(days=1)
    anteayer = ayer - datetime.timedelta(days=1)

    def campana(potrero, nombre, apertura):
        return post(
            f"/api/potreros/{potrero}/campanas",
            {"nombre": nombre, "cultivo": "Soja", "fechaInicio": apertura.isoformat()},
            201,
        )["id"]

    previa = campana(1, "Campaña anterior", anteayer)
    vista = get(f"/api/campanas/{previa}/cuaderno")
    post(
        f"/api/potreros/1/campanas/{previa}/cierre",
        {
            "version": vista["campana"]["version"],
            "fechaCierre": anteayer.isoformat(),
            "resultado": "Cosecha",
            "produccionKg": 100,
            "motivo": "Campaña anterior de prueba",
        },
        204,
    )
    cid = campana(1, "Campaña filtros", ayer)
    otra = campana(2, "Campaña del otro potrero", ayer)
    p3 = post(
        "/api/establecimientos/2/potreros",
        {"nombre": "Potrero del Ombú", "superficieHectareas": 10, "referenciaLimites": "Camino"},
        201,
    )["id"]
    ajena = campana(p3, "Campaña del Ombú", ayer)

    base = f"/api/campanas/{cid}"
    o = post(
        base + "/eventos",
        {
            "operacionId": str(uuid4()),
            "tipo": "Plaga",
            "descripcion": "Prueba exacta chapulín",
            "fechaOcurrencia": ayer.isoformat() + "T23:30:00-03:00",
            "latitud": -33.248,
            "longitud": -57.962,
            "fotos": [{"base64": FOTO, "autorCaptura": "Demo", "origenDatos": "Foto de prueba"}],
        },
    )
    clima = post(
        base + "/eventos",
        {
            "operacionId": str(uuid4()),
            "tipo": "Clima",
            "descripcion": "Prueba clima",
            "fechaOcurrencia": hoy.isoformat() + "T00:00:00-03:00",
        },
    )
    inactiva = post(
        base + "/eventos",
        {
            "operacionId": str(uuid4()),
            "tipo": "Otra",
            "descripcion": "Observación inactivada",
            "fechaOcurrencia": ayer.isoformat() + "T13:00:00-03:00",
        },
    )
    evento = next(e for e in get(base + "/cuaderno")["eventos"] if e["id"] == inactiva["id"])
    post(
        f"/api/eventos/{evento['id']}/estado",
        {"version": evento["version"], "motivo": "Ensayo inactivo"},
        204,
    )

    post(
        "/api/empresas/1/usuarios",
        {
            "email": "operario.cuaderno@prueba.local",
            "claveInicial": "Siga.Demo2026!",
            "rol": 2,
            "activa": True,
            "establecimientos": [1],
            "motivo": "Operario prueba permisos",
        },
        204,
    )
    uid = next(
        u["usuarioId"]
        for u in get("/api/empresas/1/usuarios")
        if u["email"] == "operario.cuaderno@prueba.local"
    )

    def tarea(campana_id, tipo, asignada=None):
        return post(
            f"/api/campanas/{campana_id}/tareas",
            {
                "operacionId": str(uuid4()),
                "tipo": tipo,
                "descripcion": "Trabajo de filtros",
                "fechaPrevista": ayer.isoformat(),
                "responsable": "Demo",
                "asignadoUsuarioId": asignada,
            },
        )["id"]

    def jornada(campana_id, tid, fecha, trabajo, moneda, costo, recursos=None):
        vista = get(f"/api/campanas/{campana_id}/cuaderno")
        t = next(t for t in vista["tareas"] if t["id"] == tid)
        return post(
            f"/api/tareas/{tid}/jornadas",
            {
                "operacionId": str(uuid4()),
                "versionTarea": t["version"],
                "fecha": fecha.isoformat(),
                "ejecutor": "Demo",
                "trabajoRealizado": trabajo,
                "costoTrabajo": costo,
                "moneda": moneda,
                "recursos": recursos or [],
            },
        )

    tid = tarea(cid, "Recorrida", uid)
    pendiente = tarea(cid, "Siembra pendiente", uid)
    jornada(
        cid,
        tid,
        ayer,
        "Jornada para desplegar",
        "USD",
        50,
        [{"clase": "Insumo", "nombre": "Semilla", "cantidad": 2, "unidad": "kg", "costoUnitario": 5}],
    )
    jornada(cid, tid, hoy, "Jornada de hoy", "UYU", 120)
    jornada(ajena, tarea(ajena, "Trabajo de Ombú"), hoy, "Jornada del Ombú", "USD", 250)
    jornada(otra, tarea(otra, "Trabajo de otro potrero"), hoy, "Jornada del otro potrero", "USD", 40)

    vista = get(base + "/cuaderno")
    return cid, previa, otra, ajena, o["id"], clima["id"], inactiva["id"], tid, pendiente, vista, hoy, post


def fecha_visible(contenedor, etiqueta, valor):
    bloque = contenedor.locator("div:has(> dt)").filter(has=contenedor.page.get_by_text(etiqueta, exact=True))
    expect(bloque).to_have_count(1)
    expect(bloque.locator("dd time")).to_have_text(valor)
    expect(bloque).to_be_visible()
    return bloque


def comprobar_fecha_responsive(bloques):
    for bloque in bloques:
        assert bloque.evaluate(
            """element => {
                const fecha = element.querySelector('time');
                const estilo = getComputedStyle(fecha);
                const cuerpo = getComputedStyle(document.body);
                const rect = element.closest('.registro-fechas').getBoundingClientRect();
                return estilo.fontFamily === cuerpo.fontFamily &&
                    parseFloat(estilo.fontSize) >= 15 &&
                    rect.left >= 0 && rect.right <= innerWidth + 1 &&
                    fecha.getBoundingClientRect().right <= rect.right &&
                    element.scrollWidth <= element.clientWidth + 1;
            }"""
        )


def probar_cuaderno(admin, datos):
    cid, _, otra, _, oid, clima, inactiva, tid, pendiente, vista, hoy, post = datos
    ayer = hoy - datetime.timedelta(days=1)
    admin.goto(WEB + f"/campanas/{cid}/cuaderno")
    tabs = admin.get_by_role("group", name="Secciones del cuaderno")
    observaciones = admin.locator(".operation-section").filter(
        has=admin.get_by_role("heading", name="Lo que ocurrió")
    )
    tareas = admin.locator(".operation-section").filter(
        has=admin.get_by_role("heading", name="Las intervenciones")
    )
    exacta = admin.locator(f"#observacion-{oid}")
    expect(tabs.get_by_role("button", name="Observaciones")).to_have_attribute("aria-pressed", "true")
    expect(exacta).to_be_visible()
    expect(exacta.locator(".photo-gallery img")).to_be_visible()
    evento = next(e for e in vista["eventos"] if e["id"] == oid)
    recepcion_evento = (
        datetime.datetime.fromisoformat(evento["fechaRecepcionUtc"])
        .replace(tzinfo=datetime.timezone.utc)
        .astimezone(ZONA)
    )
    fechas_obs = [
        fecha_visible(exacta, "Registrada", f"{ayer:%d/%m/%Y} 23:30:00 (Uruguay)"),
        fecha_visible(exacta, "Recibida por SIGA", f"{recepcion_evento:%d/%m/%Y %H:%M:%S} (Uruguay)"),
    ]
    admin.set_viewport_size({"width": 390, "height": 844})
    comprobar_fecha_responsive(fechas_obs)
    assert fechas_obs[1].bounding_box()["y"] > fechas_obs[0].bounding_box()["y"]
    admin.set_viewport_size({"width": 1280, "height": 720})
    expect(exacta.get_by_role("link", name="Ubicar en el mapa ↗")).to_be_visible()
    expect(tareas).not_to_be_visible()
    expect(admin.locator(".cost-sheet")).not_to_be_visible()
    expect(admin.get_by_role("button", name="+ Registrar observación")).to_be_visible()
    expect(admin.get_by_role("button", name="+ Planificar tarea")).to_be_visible()

    expect(admin.locator(f"#observacion-{inactiva}")).to_have_count(0)
    admin.get_by_label("Incluir inactivas").check()
    expect(admin.locator(f"#observacion-{inactiva}")).to_be_visible()
    admin.get_by_label("Incluir inactivas").uncheck()
    admin.locator("#observacion-hasta").fill(ayer.isoformat())
    expect(exacta).to_be_visible()
    expect(admin.locator(f"#observacion-{clima}")).to_have_count(0)
    admin.locator("#observacion-hasta").fill("")
    admin.locator("#observacion-desde").fill(hoy.isoformat())
    expect(exacta).to_have_count(0)
    expect(admin.locator(f"#observacion-{clima}")).to_be_visible()
    admin.locator("#observacion-desde").fill("")
    admin.get_by_label("Tipo de observación").select_option("Clima")
    expect(exacta).to_have_count(0)

    admin.get_by_role("button", name="+ Registrar observación").click()
    admin.get_by_label("Qué observaste").fill("Borrador conservado")
    tabs.get_by_role("button", name="Tareas y jornadas").click()
    expect(admin.get_by_label("Qué observaste")).to_have_value("Borrador conservado")
    expect(observaciones).not_to_be_visible()
    expect(tareas).to_be_visible()

    tarjeta = tareas.locator(".task-entry").filter(has=admin.get_by_role("heading", name="Recorrida"))
    t = next(t for t in vista["tareas"] if t["id"] == tid)
    registro = (
        datetime.datetime.fromisoformat(t["fechaRegistroUtc"])
        .replace(tzinfo=datetime.timezone.utc)
        .astimezone(ZONA)
    )
    fechas_tarea = [
        fecha_visible(
            tarjeta.locator(":scope > .registro-fechas"),
            "Registro de la tarea",
            f"{registro:%d/%m/%Y %H:%M:%S} (Uruguay)",
        ),
        fecha_visible(tarjeta.locator(":scope > .registro-fechas"), "Fecha prevista", f"{ayer:%d/%m/%Y}"),
    ]
    expect(tarjeta.get_by_text("Jornada para desplegar")).not_to_be_visible()
    tarjeta.locator(".jornadas-grupo > summary").click()
    expect(tarjeta.get_by_text("Jornada para desplegar")).to_be_visible()
    j = next(j for j in t["jornadas"] if j["trabajoRealizado"] == "Jornada para desplegar")
    recepcion = (
        datetime.datetime.fromisoformat(j["fechaRecepcionUtc"])
        .replace(tzinfo=datetime.timezone.utc)
        .astimezone(ZONA)
    )
    jornada = tarjeta.locator(".execution-entry").filter(has_text="Jornada para desplegar")
    fechas_jornada = [
        fecha_visible(jornada, "Fecha de ejecución", f"{ayer:%d/%m/%Y}"),
        fecha_visible(jornada, "Recepción de la jornada", f"{recepcion:%d/%m/%Y %H:%M:%S} (Uruguay)"),
    ]
    admin.set_viewport_size({"width": 390, "height": 844})
    comprobar_fecha_responsive(fechas_tarea + fechas_jornada)
    assert fechas_tarea[1].bounding_box()["y"] > fechas_tarea[0].bounding_box()["y"]
    assert fechas_jornada[1].bounding_box()["y"] > fechas_jornada[0].bounding_box()["y"]
    admin.set_viewport_size({"width": 1280, "height": 720})
    print("OK fechas: valores, tipografía del cuerpo y lectura en una pantalla de 390 px")

    admin.locator("#cuaderno-tarea").select_option(str(pendiente))
    expect(tarjeta).to_have_count(0)
    expect(tareas.get_by_role("heading", name="Siembra pendiente")).to_be_visible()
    admin.locator("#cuaderno-tarea").select_option("0")
    admin.locator("#cuaderno-estado").select_option("En curso")
    expect(tareas.get_by_role("heading", name="Siembra pendiente")).to_have_count(0)
    expect(tarjeta).to_be_visible()
    admin.get_by_label("Ejecución desde").fill(hoy.isoformat())
    expect(tarjeta.get_by_text("Jornada para desplegar")).to_have_count(0)
    expect(tarjeta.locator(".jornadas-grupo > summary")).to_have_text("Jornadas de ejecución (1)")
    admin.get_by_label("Ejecución hasta").fill(ayer.isoformat())
    expect(tareas.get_by_text("La fecha desde no puede ser posterior a hasta.")).to_be_visible()
    expect(tareas.get_by_text("No hay tareas que coincidan con los filtros.")).to_be_visible()
    admin.get_by_role("button", name="Limpiar filtros").click()
    expect(tareas.locator(".task-entry")).to_have_count(2)
    expect(admin.locator("#cuaderno-estado")).to_have_value("")
    expect(admin.get_by_label("Ejecución desde")).to_have_value("")

    tabs.get_by_role("button", name="Costos").click()
    expect(tareas).not_to_be_visible()
    expect(admin.locator(".cost-sheet")).to_be_visible()
    comprobar_costos(admin, {"USD": 60, "UYU": 120})
    expect(admin.get_by_label("Qué observaste")).to_have_value("Borrador conservado")
    admin.get_by_role("button", name="Chat SIGA").click()
    admin.get_by_label("Escribí tu pregunta").fill("te llegó prueba exacta chapulín")
    admin.get_by_role("button", name="Enviar", exact=True).click()
    enlace = admin.get_by_role("link", name="Ver observación ↗")
    enlace.click()
    expect(exacta).to_be_visible()
    expect(exacta).to_be_in_viewport()
    expect(admin.get_by_label("Tipo de observación")).to_have_value("")
    expect(admin.get_by_label("Qué observaste")).to_have_value("Borrador conservado")
    expect(admin.get_by_label("Chat de SIGA")).to_be_visible()
    expect(admin.get_by_text("te llegó prueba exacta chapulín", exact=True)).to_be_visible()
    assert admin.url.endswith(f"#observacion-{oid}") and len(admin.context.pages) == 1
    admin.get_by_label("Tipo de observación").select_option("Clima")
    expect(exacta).to_have_count(0)
    enlace.click()
    expect(exacta).to_be_visible()

    nueva = post(
        f"/api/campanas/{cid}/eventos",
        {
            "operacionId": str(uuid4()),
            "tipo": "Clima",
            "descripcion": "Recién guardada desde otra sesión",
            "fechaOcurrencia": datetime.datetime.now(ZONA).isoformat(),
        },
    )
    admin.get_by_label("Escribí tu pregunta").fill("te llegó recién guardada desde otra sesión")
    admin.get_by_role("button", name="Enviar", exact=True).click()
    nuevo_id = nueva["id"]
    admin.locator(f'.siga-chat-fuente a[href$="#observacion-{nuevo_id}"]').click()
    expect(admin.locator(f"#observacion-{nueva['id']}")).to_be_visible()
    expect(admin.get_by_label("Qué observaste")).to_have_value("Borrador conservado")
    print(
        "OK pestañas, filtros de observaciones y tareas, jornadas, horas uruguayas, fotos, costos y borrador"
    )
    externa = post(
        f"/api/campanas/{otra}/eventos",
        {
            "operacionId": str(uuid4()),
            "tipo": "Clima",
            "descripcion": "Registro exclusivo de campaña vecina",
            "fechaOcurrencia": datetime.datetime.now(ZONA).isoformat(),
        },
    )
    admin.get_by_label("Escribí tu pregunta").fill("buscar registro exclusivo de campaña vecina")
    admin.get_by_role("button", name="Enviar", exact=True).click()
    otro_id = externa["id"]
    admin.locator(f'.siga-chat-fuente a[href$="#observacion-{otro_id}"]').click()
    expect(admin.locator(f"#observacion-{otro_id}")).to_be_visible()
    expect(admin.locator(f"#observacion-{otro_id}")).to_be_in_viewport()
    expect(exacta).to_have_count(0)
    expect(admin.get_by_label("Chat de SIGA")).to_be_visible()
    expect(admin.get_by_text("te llegó prueba exacta chapulín", exact=True)).to_be_visible()
    assert len(admin.context.pages) == 1
    print(
        "OK chat: mismo registro con filtro repetido, observación nueva y otra campaña; historial conservado"
    )


def comprobar_costos(page, esperados):
    totales = page.locator(".cost-sheet:visible .cost-total")
    expect(totales).to_have_count(len(esperados))

    for moneda, total in esperados.items():
        valor = totales.filter(has=page.locator("span", has_text=moneda)).locator("strong").inner_text()
        assert float(valor.replace(",", ".")) == total, (moneda, valor, total)


def probar_informes(browser, admin, datos):
    cid, previa, otra, ajena, _, _, _, _, _, _, _, _ = datos
    admin.goto(WEB + "/empresas/1/informes")
    est = admin.locator("#informe-establecimiento")
    pot = admin.locator("#informe-potrero")
    camp = admin.locator("#informe-campana")
    resultados = admin.locator(".report-campaign")
    expect(resultados).to_have_count(4)
    comprobar_costos(admin, {"USD": 350, "UYU": 120})
    est.select_option("1")
    expect(resultados).to_have_count(3)
    comprobar_costos(admin, {"USD": 100, "UYU": 120})
    pot.select_option("1")
    expect(resultados).to_have_count(2)
    camp.select_option(str(cid))
    expect(resultados).to_have_count(1)
    expect(resultados).to_contain_text("Campaña filtros")
    comprobar_costos(admin, {"USD": 60, "UYU": 120})
    est.select_option("2")
    expect(pot).to_have_value("0")
    expect(camp).to_have_value("0")
    expect(resultados).to_have_count(1)
    expect(resultados).to_contain_text("Campaña del Ombú")
    comprobar_costos(admin, {"USD": 250})
    est.select_option("0")
    camp.select_option(str(otra))
    expect(resultados).to_have_count(1)
    comprobar_costos(admin, {"USD": 40})
    camp.select_option(str(previa))
    expect(resultados).to_have_count(1)
    comprobar_costos(admin, {})

    operario = login(browser, "operario.cuaderno@prueba.local")
    operario.goto(WEB + f"/campanas/{cid}/cuaderno")
    expect(
        operario.get_by_role("group", name="Secciones del cuaderno").get_by_role("button", name="Costos")
    ).to_have_count(0)
    expect(operario.locator(".cost-sheet")).to_have_count(0)
    operario.get_by_role("button", name="Tareas y jornadas").click()
    operario.locator(".task-entry").filter(has=operario.get_by_role("heading", name="Recorrida")).locator(
        ".jornadas-grupo > summary"
    ).click()
    expect(operario.locator(".execution-entry").first).to_be_visible()
    expect(operario.get_by_text("Recepción de la jornada", exact=True).first).to_be_visible()
    expect(operario.locator(".execution-entry").get_by_text("Total:", exact=False)).to_have_count(0)
    operario.goto(WEB + "/empresas/1/informes")
    expect(operario.locator(".report-campaign")).to_have_count(3)
    expect(operario.locator("#informe-establecimiento option[value='2']")).to_have_count(0)
    expect(operario.locator(f"#informe-campana option[value='{ajena}']")).to_have_count(0)
    expect(operario.locator(".cost-sheet")).to_have_count(0)

    tecnico = login(browser, "tecnico@siga.demo")
    tecnico.goto(WEB + "/empresas/1/informes")
    expect(tecnico.locator(".report-campaign")).to_have_count(3)
    comprobar_costos(tecnico, {"USD": 100, "UYU": 120})
    expect(tecnico.locator("#informe-establecimiento option[value='2']")).to_have_count(0)
    print("OK informe: Todos, establecimiento, potrero, campaña, costos por moneda y permisos")


def verificar():
    with tempfile.TemporaryDirectory() as temp:
        env = {
            k: v for k, v in os.environ.items() if not k.lower().startswith(("siga__", "connectionstrings__"))
        }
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
                    probar_cuaderno(admin, datos)
                    probar_informes(browser, admin, datos)
                    browser.close()
            finally:
                for proceso in reversed(procesos):
                    proceso.terminate()
                    proceso.wait(timeout=10)


if __name__ == "__main__":
    verificar()
