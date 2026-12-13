"""Ensayo local de Gemini: transporte simulado, sin clave ni llamadas reales."""

import base64
import datetime
import json
import os
import sqlite3
import subprocess
import sys
import tempfile
import urllib.request
from pathlib import Path
from uuid import uuid4
from zoneinfo import ZoneInfo

from playwright.sync_api import expect, sync_playwright
from verify_jornada_browser import ROOT, WEB, API, EXPO, esperar
from verify_cuaderno_browser import login

ZONA = ZoneInfo("America/Montevideo")
FOTO = (ROOT / "docs/demo-ia/hoja-demo.png").read_bytes()
OTRA_FOTO = base64.b64decode(
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl6jEAAAAAASUVORK5CYII="
)


def verificar():
    with tempfile.TemporaryDirectory(prefix="siga-ia-") as temp:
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
                proceso = subprocess.Popen(args, cwd=carpeta, env=opciones, stdout=log, stderr=log)
                procesos.append(proceso)
                esperar(url + "/healthz", proceso)
                return proceso

            def parar(p):
                p.terminate()
                p.wait(timeout=10)
                procesos.remove(p)

            def contador():
                with urllib.request.urlopen(API + "/__pruebas/llamadas") as r:
                    return json.load(r)

            try:
                servidor = iniciar("Siga.Checks", API, "normal")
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
                    sur = login(browser, "sur@siga.demo")

                    def cliente(page):
                        csrf = page.request.get(WEB + "/api/csrf").json()["token"]

                        def post(ruta, datos, estado=200):
                            r = page.request.post(WEB + ruta, headers={"X-CSRF-TOKEN": csrf}, data=datos)
                            assert r.status == estado, (ruta, r.status, r.text())
                            return r.json() if estado != 204 else None

                        return post

                    post = cliente(admin)
                    post_sur = cliente(sur)
                    ahora = datetime.datetime.now(ZONA)
                    dia = ahora.date() if ahora.hour >= 17 else ahora.date() - datetime.timedelta(days=1)
                    palabra_dia = "hoy" if dia == ahora.date() else "ayer"
                    inicio = (dia - datetime.timedelta(days=2)).isoformat()

                    def campana(post, p, nombre):
                        return post(
                            f"/api/potreros/{p}/campanas",
                            {"nombre": nombre, "cultivo": "Soja", "fechaInicio": inicio},
                            201,
                        )["id"]

                    cid = campana(post, 1, "Campaña ficticia IA")
                    distinta = campana(post, 2, "Campaña de otro potrero")
                    datos_sur = sur.request.get(WEB + "/api/empresas").json()[0]
                    e_sur = sur.request.get(WEB + f"/api/empresas/{datos_sur['id']}/establecimientos").json()[
                        0
                    ]
                    p_sur = post_sur(
                        f"/api/establecimientos/{e_sur['id']}/potreros",
                        {"nombre": "Potrero 1", "superficieHectareas": 5, "referenciaLimites": "Demo"},
                        201,
                    )["id"]
                    cid_sur = campana(post_sur, p_sur, "Campaña ficticia de Sur")

                    def evento(post, c, descripcion, hora, fotos=None):
                        return post(
                            f"/api/campanas/{c}/eventos",
                            {
                                "operacionId": str(uuid4()),
                                "tipo": "Observación de demo",
                                "descripcion": descripcion,
                                "fechaOcurrencia": dia.isoformat() + "T" + hora + ":00-03:00",
                                "fotos": [
                                    {
                                        "base64": base64.b64encode(f).decode(),
                                        "autorCaptura": "Ficticio",
                                        "origenDatos": "Ilustración demo",
                                    }
                                    for f in fotos or []
                                ],
                            },
                        )["id"]

                    dentro = evento(post, cid, "Hojas con manchas de demo", "15:00", [FOTO, OTRA_FOTO])
                    borde = evento(post, cid, "Inicio de intervalo ficticio", "14:00")
                    fuera = evento(post, cid, "Fin de intervalo ficticio", "16:00")
                    recibido = evento(post, cid, "Recepción ficticia en intervalo", "13:30")
                    otro = evento(post, distinta, "Otro potrero ficticio", "15:00")
                    ajena = evento(post_sur, cid_sur, "Registro PRIVADO de otra cuenta", "15:00", [FOTO])
                    vista = admin.request.get(WEB + f"/api/campanas/{cid}/cuaderno").json()
                    fotos = next(e["fotos"] for e in vista["eventos"] if e["id"] == dentro)
                    foto_id, otra_id = (f["id"] for f in fotos)
                    with sqlite3.connect(base) as db:
                        db.execute(
                            "UPDATE Eventos SET FechaRecepcionUtc = ? WHERE Id = ?",
                            (dia.isoformat() + " 18:05:00", recibido),
                        )
                        for i in (dentro, borde, fuera, otro, ajena):
                            db.execute(
                                "UPDATE Eventos SET FechaRecepcionUtc = ? WHERE Id = ?",
                                (dia.isoformat() + " 19:05:00", i),
                            )
                        db.commit()

                    q1 = f"¿Qué observaciones hubo {palabra_dia} entre las 14 y las 16 en el Potrero 1?"
                    q2 = f"Mostrame las observaciones que ocurrieron {palabra_dia} de las dos a las cuatro de la tarde en el Potrero 1"
                    qr = f"¿Qué observaciones llegaron {palabra_dia} entre las 14 y las 16 en el Potrero 1?"
                    qv = f"¿Qué observaciones hubo {palabra_dia} entre las 14 y las 16 en el Potrero 2?"

                    def consultar(post, pregunta, ia=True):
                        return post("/api/chat/consulta", {"pregunta": pregunta, "demoIA": ia})

                    def ids(r):
                        return {f["observacionId"] for f in r["fuentes"]}

                    assert admin.request.get(WEB + "/api/chat/estado").json()["disponible"]
                    for q in (q1, q2):
                        r = consultar(post, q)
                        assert r["modo"] == "gemini" and ids(r) == {dentro, borde}, r
                        assert "por ocurrencia" in r["texto"]
                        r2 = consultar(post, q, False)
                        assert r2["modo"] == "reglas" and ids(r2) == {dentro, borde}, r2
                    r = consultar(post, qr)
                    assert r["modo"] == "gemini" and ids(r) == {recibido} and "por recepción" in r["texto"], r
                    assert ids(consultar(post_sur, q1)) == {ajena}
                    assert ids(consultar(post, qv)) == {otro}
                    ocurre = consultar(post, "¿Cuándo ocurrió la observación hojas con manchas de demo?")
                    llega = consultar(post, "¿A qué hora llegó la observación hojas con manchas de demo?")
                    assert (
                        ids(ocurre) == {dentro} and f"Ocurrió el {dia:%d/%m/%Y} 15:00:00" in ocurre["texto"]
                    )
                    assert (
                        ids(llega) == {dentro}
                        and f"Recibida por SIGA el {dia:%d/%m/%Y} 16:05:00" in llega["texto"]
                    )

                    sin_resultados = consultar(
                        post, f"¿Qué observaciones hubo {palabra_dia} entre las 8 y las 9 en el Potrero 1?"
                    )
                    assert sin_resultados["modo"] == "gemini" and not ids(sin_resultados)
                    assert not ids(
                        consultar(
                            post,
                            f"¿Qué observaciones hubo {palabra_dia} entre las 16 y las 14 en el Potrero 1?",
                        )
                    )
                    assert admin.request.get(WEB + f"/api/chat/observaciones/{cid_sur}/{ajena}").status == 404
                    assert sur.request.get(WEB + f"/api/chat/observaciones/{cid}/{dentro}").status == 404
                    post_sur(f"/api/chat/fotos/{foto_id}/analizar", {}, 404)
                    post(f"/api/chat/fotos/{otra_id}/analizar", {}, 403)
                    assert contador()["fotos"] == 0
                    antes = contador()["llamadas"]
                    consultar(post, q1 + " información PRIVADO", True)
                    assert contador()["llamadas"] == antes
                    foto = post(f"/api/chat/fotos/{foto_id}/analizar", {})
                    assert (
                        base64.b64decode(foto["original"]) == FOTO
                        and "SIMULADO" in foto["analisis"]["queSeVe"]
                    )
                    print(
                        "OK transporte simulado: dos frases, ocurrencia/recepción, límites, sin resultados, aislamiento, foto original y privacidad",
                        flush=True,
                    )

                    admin.goto(WEB + f"/campanas/{cid}/cuaderno")
                    admin.get_by_role("button", name="Chat SIGA").click()
                    admin.set_viewport_size({"width": 1280, "height": 520})
                    admin.get_by_label("Consulta ficticia · usar Gemini").check()
                    panel = admin.get_by_label("Chat de SIGA")
                    expect(panel.locator(".siga-chat-estado")).to_contain_text("Gemini activo")
                    expect(panel.locator("#chat-potrero")).not_to_be_visible()
                    assert panel.get_by_role("log").bounding_box()["height"] > panel.bounding_box()["height"] * 0.5
                    expect(panel.get_by_label("Escribí tu pregunta")).to_be_in_viewport()
                    admin.get_by_label("Escribí tu pregunta").fill(q1)
                    admin.get_by_role("button", name="Enviar", exact=True).click()
                    expect(
                        admin.get_by_text("Interpretación: Gemini · resultados verificados por SIGA")
                    ).to_be_visible()
                    admin.get_by_role("button", name="Analizar foto").click()
                    expect(admin.get_by_alt_text("Imagen original de demo")).to_be_visible()
                    expect(
                        admin.get_by_text("SIMULADO: hojas verdes con puntos marrones.", exact=False)
                    ).to_be_visible()
                    admin.locator(f'.siga-chat-fuente a[href$="#observacion-{dentro}"]').click()
                    expect(admin.locator(f"#observacion-{dentro}")).to_be_in_viewport()
                    expect(admin.get_by_label("Chat de SIGA")).to_be_visible()
                    expect(admin.get_by_text(q1, exact=True)).to_be_visible()
                    assert len(admin.context.pages) == 1

                    movil = browser.new_context(
                        viewport={"width": 390, "height": 844}, is_mobile=True, has_touch=True
                    ).new_page()
                    movil.goto(EXPO)
                    movil.get_by_label("Correo electrónico").fill("admin@siga.demo")
                    movil.get_by_label("Contraseña").fill("Siga.Demo2026!")
                    movil.get_by_role("button", name="Ingresar", exact=True).click()
                    movil.get_by_role("button", name="◌  Chat SIGA").click()
                    movil.get_by_role("button", name="Consulta ficticia · usar Gemini", exact=True).click()
                    movil.get_by_label("Escribí tu pregunta").fill(q2)
                    movil.get_by_role("button", name="Enviar", exact=True).click()
                    expect(
                        movil.get_by_text("Interpretación: Gemini · resultados verificados por SIGA")
                    ).to_be_visible()
                    movil.get_by_role("button", name="Analizar foto", exact=True).click()
                    expect(movil.get_by_label("Imagen original de demo")).to_be_visible()
                    expect(
                        movil.get_by_text("SIMULADO: hojas verdes con puntos marrones.", exact=False)
                    ).to_be_visible()
                    movil.get_by_role("button", name="Ver observación", exact=True).first.click()
                    expect(movil.get_by_text("Hojas con manchas de demo", exact=True)).to_be_visible()
                    assert contador()["fotos"] == 3 and contador()["llamadas"] == contador()["validas"]
                    print(
                        "OK navegador: Chat SIGA web y Expo, consulta interpretada por transporte simulado, foto, enlaces e historial",
                        flush=True,
                    )

                    parar(servidor)
                    for modo in (
                        "invalida",
                        "malformada",
                        "falla",
                        "cuota",
                        "sin-clave",
                        "desactivada",
                        "sin-confirmacion",
                    ):
                        servidor = iniciar("Siga.Checks", API, modo)
                        r = consultar(post, q1)
                        assert r["modo"] == "reglas" and ids(r) == {dentro, borde}, (modo, r)
                        r = consultar(post, q2)
                        assert r["modo"] == "reglas" and ids(r) == {dentro, borde}, (modo, r)
                        foto = post(f"/api/chat/fotos/{foto_id}/analizar", {})
                        assert base64.b64decode(foto["original"]) == FOTO
                        if modo != "invalida":
                            assert foto["analisis"] is None and "no disponible" in foto["mensaje"]
                        if modo == "cuota":
                            assert contador()["llamadas"] == 1
                            assert not admin.request.get(WEB + "/api/chat/estado").json()["disponible"]
                        if modo in ("sin-clave", "desactivada", "sin-confirmacion"):
                            assert contador()["llamadas"] == 0
                        print(f"OK {modo}: respaldo por reglas y foto original", flush=True)
                        parar(servidor)

                    servidor = iniciar("Siga.Checks", API, "vision-invalida")
                    foto = post(f"/api/chat/fotos/{foto_id}/analizar", {})
                    assert foto["analisis"] is None and base64.b64decode(foto["original"]) == FOTO
                    print(
                        "OK se rechaza un análisis que intenta diagnosticar o indicar tratamiento", flush=True
                    )
                    parar(servidor)

                    servidor = iniciar("Siga.Api", API)
                    assert not admin.request.get(WEB + "/api/chat/estado").json()["disponible"]
                    assert ids(consultar(post, q1)) == {dentro, borde}
                    foto = post(f"/api/chat/fotos/{foto_id}/analizar", {})
                    assert foto["analisis"] is None and base64.b64decode(foto["original"]) == FOTO
                    admin.get_by_role("button", name="Analizar foto").click()
                    expect(
                        admin.get_by_text("Análisis de fotos no disponible. Se conserva la imagen original.")
                    ).to_be_visible()
                    expect(admin.get_by_alt_text("Imagen original de demo")).to_be_visible()
                    movil.get_by_role("button", name="Analizar foto", exact=True).click()
                    expect(
                        movil.get_by_text("Análisis de fotos no disponible. Se conserva la imagen original.")
                    ).to_be_visible()
                    expect(movil.get_by_label("Imagen original de demo")).to_be_visible()
                    print(
                        "OK API real sin clave: integración desactivada, consulta y foto disponibles sin Google",
                        flush=True,
                    )
                    browser.close()
                log.flush()
                registrado = logpath.read_text(encoding="utf-8")
                for privado in (
                    q1,
                    q2,
                    "clave-ficticia-solo-prueba",
                    "SIMULADO: hojas verdes",
                    base64.b64encode(FOTO).decode()[:100],
                    "información PRIVADO",
                ):
                    assert privado not in registrado, "No deben aparecer datos de consulta en los logs"
                print("OK sin preguntas, imagen, análisis ni clave ficticia en logs", flush=True)
            finally:
                for p in reversed(procesos):
                    p.terminate()
                    p.wait(timeout=10)


if __name__ == "__main__":
    verificar()
