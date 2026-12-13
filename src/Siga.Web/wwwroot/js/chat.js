import { buscarPendientes, fechaUruguay } from './chat-busqueda.js';
const prefijo = 'siga.chat.historial.';

async function leer(ruta, opciones = {}) {
  const respuesta = await fetch(ruta, {
    ...opciones,
    headers: { Accept: 'application/json', ...opciones.headers },
    cache: 'no-store',
  });

  if (!respuesta.ok) {
    const cuerpo = await respuesta.json().catch(() => null);
    throw Object.assign(new Error(cuerpo?.mensaje ?? 'No se pudo consultar SIGA.'), {
      status: respuesta.status,
    });
  }

  return respuesta.json();
}

export function potrerosChat() {
  return leer('/api/chat/potreros');
}

export function estadoGemini() {
  return leer('/api/chat/estado');
}

export async function analizarFoto(id) {
  const { token } = await leer('/api/csrf');
  return leer('/api/chat/fotos/' + id + '/analizar', {
    method: 'POST',
    headers: { 'X-CSRF-TOKEN': token },
  });
}

export async function consultarChat(pregunta, potrero, campana, limitarPotrero, cuenta, demoIA) {
  let pendientes = [];

  try {
    const { listar, leer: leerCampo } = await import('../campo/campo-store.js');
    const catalogo = await leerCampo('meta', 'catalogo:' + cuenta);
    const lista = (await listar()).filter(
      (o) => o.usuarioId === cuenta && o.tipo === 'evento' && o.estado !== 'enviado',
    );
    pendientes = buscarPendientes(
      lista.map((o) => ({
        id: o.id,
        descripcion: o.body.descripcion,
        campana: o.campana,
        campanaId: o.campanaId,
        potrero: o.potrero,
        potreroId: catalogo?.data?.campos?.find((c) => c.cuaderno.campana.id === o.campanaId)?.cuaderno
          .potrero.id,
        registrada: fechaUruguay(o.body.fechaOcurrencia),
      })),
      pregunta,
      potrero,
      campana,
      limitarPotrero,
    );
  } catch {}
  try {
    const { token } = await leer('/api/csrf');
    const respuesta = await leer('/api/chat/consulta', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
      body: JSON.stringify({
        pregunta,
        potreroId: potrero,
        campanaId: campana,
        limitarPotrero,
        demoIA: !!demoIA,
        pendientes: pendientes.map((p) => p.id),
      }),
    });

    return { respuesta, pendientes };
  } catch (e) {
    if (pendientes.length && (!e.status || e.status >= 500))
      return {
        respuesta: { texto: 'No pude consultar SIGA. No puedo confirmar el envío.', fuentes: [] },
        pendientes,
      };

    throw e;
  }
}

export function cargarHistorial(cuenta) {
  if (!cuenta) return null;

  return JSON.parse(sessionStorage.getItem(prefijo + cuenta) ?? 'null');
}

export function guardarHistorial(cuenta, estado) {
  if (cuenta) sessionStorage.setItem(prefijo + cuenta, JSON.stringify(estado));
}

function limpiarHistorial() {
  for (const clave of Object.keys(sessionStorage)) {
    if (clave.startsWith(prefijo)) sessionStorage.removeItem(clave);
  }
}

document.addEventListener(
  'submit',
  (evento) => {
    if (
      evento.target instanceof HTMLFormElement &&
      new URL(evento.target.action).pathname.toLowerCase() === '/account/logout'
    )
      limpiarHistorial();
  },
  true,
);

function alNavegar() {
  if (location.pathname.toLowerCase() === '/account/login') limpiarHistorial();
  if (/^#observacion-\d+$/.test(location.hash)) {
    requestAnimationFrame(() =>
      document.getElementById(location.hash.slice(1))?.scrollIntoView({ block: 'start' }),
    );
  }
}

window.addEventListener('pageshow', alNavegar);
window.addEventListener('hashchange', alNavegar);

if (window.Blazor?.addEventListener) window.Blazor.addEventListener('enhancedload', alNavegar);

alNavegar();

window.sigaMostrarObservacion = (id) => {
  requestAnimationFrame(() =>
    document.getElementById('observacion-' + id)?.scrollIntoView({ block: 'start' }),
  );
};

export function mostrarUltimoMensaje(historial) {
  if (historial) historial.scrollTop = historial.scrollHeight;
}
