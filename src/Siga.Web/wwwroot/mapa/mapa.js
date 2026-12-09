'use strict';
const $ = (id) => document.getElementById(id);
const message = (text) => {
  $('message').textContent = text;
};
let registros = [],
  establecimientos = [],
  dibujando = false,
  puntos = [],
  trazo = null,
  ubicacion = null,
  ocupado = false;
const mapa = L.map('map').setView([-33, -56], 7);
L.control.scale({ imperial: false }).addTo(mapa);
const capas = L.featureGroup().addTo(mapa);
// Cuadrícula local: no pide mapas ni transmite coordenadas a otro servicio.
const Cuadricula = L.GridLayer.extend({
  createTile(coords) {
    const tile = document.createElement('canvas');
    tile.width = tile.height = 256;
    const ctx = tile.getContext('2d');
    ctx.strokeStyle = '#c9cbb6';
    ctx.strokeRect(0, 0, 256, 256);
    ctx.fillStyle = '#686d5b';
    ctx.font = '11px monospace';
    const ll = mapa.unproject(L.point(coords.x * 256, coords.y * 256), coords.z);
    ctx.fillText(ll.lat.toFixed(3) + ' / ' + ll.lng.toFixed(3), 10, 20);
    return tile;
  },
});
new Cuadricula({ attribution: 'Cuadrícula local · coordenadas WGS84' }).addTo(mapa);
function nodo(tag, text) {
  const el = document.createElement(tag);
  el.textContent = text;
  return el;
}
function popup(titulo, detalle, url) {
  const box = document.createElement('div');
  box.append(nodo('b', titulo), nodo('p', detalle));
  if (url) {
    const a = nodo('a', 'Abrir registro ↗');
    a.href = url;
    box.append(a);
  }
  return box;
}
async function api(url, options = {}) {
  const r = await fetch(url, { credentials: 'same-origin', ...options });
  if (r.status === 401) throw Error('Ingresá a SIGA para ver tus registros.');
  if (!r.ok) {
    let data;
    try {
      data = await r.json();
    } catch {}
    throw Error(data?.mensaje || 'No se pudo completar la operación.');
  }
  return r.status === 204 ? null : r.json();
}
function elegido() {
  return registros.find((r) => String(r.potrero.id) === $('plot').value);
}
function mostrarEstablecimientos(seleccion) {
  const elegido = seleccion ? registros.find((r) => String(r.potrero.id) === seleccion) : null;
  for (const e of establecimientos) {
    if (elegido && elegido.potrero.establecimientoId !== e.id) continue;

    const punto = [e.latitud, e.longitud];
    L.circleMarker(punto, {
      radius: 10,
      color: '#245a70',
      fillColor: '#5b9db2',
      fillOpacity: 1,
      weight: 3,
    })
      .bindPopup(popup(e.nombre, 'Establecimiento · ' + e.empresa, '/establecimientos/' + e.id))
      .addTo(capas);

    const item = document.createElement('article');
    item.append(nodo('h3', e.nombre), nodo('p', 'Establecimiento · ' + e.empresa));
    const boton = nodo('button', 'Ubicar establecimiento ↗');
    boton.type = 'button';
    boton.onclick = () => mapa.setView(punto, 15);
    item.append(boton);
    $('list').append(item);
  }
}
function mostrar() {
  capas.clearLayers();
  $('list').replaceChildren();
  const seleccion = $('plot').value;
  mostrarEstablecimientos(seleccion);
  for (const r of registros.filter((r) => !seleccion || String(r.potrero.id) === seleccion)) {
    const p = r.potrero;
    const item = document.createElement('article');
    item.append(nodo('h3', p.nombre), nodo('p', r.empresa + ' · ' + r.establecimiento));
    if (p.limitesGeoJson) {
      try {
        L.geoJSON(JSON.parse(p.limitesGeoJson), { style: { color: '#48553b', fillOpacity: 0.18 } })
          .bindPopup(
            popup(
              p.nombre,
              'Límite registrado · ' + p.superficieHectareas + ' ha declaradas',
              '/establecimientos/' + p.establecimientoId,
            ),
          )
          .addTo(capas);
      } catch {
        item.append(nodo('p', 'No se pudo leer el límite guardado.'));
      }
    }
    const accionesUbicacion = nodo('div', '');
    accionesUbicacion.className = 'acciones-ubicacion';
    const tienePunto = p.latitud !== null && p.longitud !== null;
    if (tienePunto) {
      L.circleMarker([p.latitud, p.longitud], { radius: 8, color: '#48553b', fillOpacity: 1 })
        .bindPopup(
          popup(p.nombre, 'Punto de referencia del potrero', '/establecimientos/' + p.establecimientoId),
        )
        .addTo(capas);
      const boton = nodo('button', 'Ubicar potrero');
      boton.type = 'button';
      boton.onclick = () => mapa.setView([p.latitud, p.longitud], 15);
      accionesUbicacion.append(boton);
    } else {
      item.append(nodo('p', 'Sin punto de referencia.'));
    }

    if (r.puedeEditarUbicacion) {
      const boton = nodo('button', tienePunto ? 'Editar ubicación' : 'Establecer ubicación');
      boton.type = 'button';
      if (tienePunto) boton.className = 'editar-ubicacion';
      boton.onclick = () => comenzarUbicacion(p, tienePunto);
      accionesUbicacion.append(boton);
    }
    if (accionesUbicacion.childElementCount) item.append(accionesUbicacion);

    for (const e of r.eventos) {
      L.circleMarker([e.latitud, e.longitud], { radius: 7, color: '#ad4229', fillOpacity: 1 })
        .bindPopup(popup(e.tipo, e.descripcion, '/campanas/' + e.campanaId + '/cuaderno'))
        .addTo(capas);
      const btn = nodo('button', 'Evento #' + e.id + ' · ' + e.tipo);
      btn.onclick = () => mapa.setView([e.latitud, e.longitud], 16);
      item.append(nodo('p', 'Campaña: ' + e.campana), btn);
    }
    $('list').append(item);
  }
  const r = elegido();
  $('editor').hidden = !r?.puedeEditar;
  $('geometry').value = r?.potrero.limitesGeoJson || '';
  $('reason').value = '';
  mostrarErrorMotivo('');
  if (!$('list').children.length)
    $('list').append(
      nodo('p', 'No hay establecimientos con coordenadas ni potreros autorizados para mostrar.'),
    );
}
function encuadrar() {
  const b = capas.getBounds();
  if (b.isValid()) mapa.fitBounds(b.pad(0.12), { maxZoom: 16 });
  else message('No hay ubicaciones en esta selección. La lista conserva todos los potreros.');
}
async function cargar() {
  const seleccion = $('plot').value;
  [registros, establecimientos] = await Promise.all([api('/api/mapa'), api('/api/mapa/establecimientos')]);
  $('plot').replaceChildren(new Option('Todo mi territorio', ''));
  for (const r of registros)
    $('plot').add(new Option(r.empresa + ' / ' + r.establecimiento + ' / ' + r.potrero.nombre, r.potrero.id));
  $('plot').value = seleccion;
  mostrar();
  message('Solo se muestran tus empresas y establecimientos autorizados.');
}
function cancelarDibujo() {
  dibujando = false;
  puntos = [];
  if (trazo) mapa.removeLayer(trazo);
  trazo = null;
  $('finish').disabled = true;
}
function cerrarUbicacion() {
  if (ubicacion?.marca) ubicacion.marca.remove();
  ubicacion = null;
  $('editor-ubicacion').hidden = true;
  $('editor').hidden = !elegido()?.puedeEditar;
  $('guardar-ubicacion').disabled = true;
}
function comenzarUbicacion(potrero, tienePunto) {
  if (ocupado) return;

  cancelarDibujo();
  cerrarUbicacion();
  ubicacion = { potrero, punto: null, marca: null };
  $('titulo-ubicacion').textContent =
    (tienePunto ? 'Editar ubicación de ' : 'Establecer ubicación de ') + potrero.nombre;
  $('punto-elegido').textContent = 'Hacé clic en el mapa para elegir el punto.';
  $('editor-ubicacion').hidden = false;
  $('editor').hidden = true;
  $('editor-ubicacion').scrollIntoView({ block: 'nearest' });
}
function previsualizarUbicacion(latlng) {
  const punto = latlng.wrap();
  ubicacion.punto = {
    latitud: Number(punto.lat.toFixed(7)),
    longitud: Number(punto.lng.toFixed(7)),
  };

  if (ubicacion.marca) ubicacion.marca.remove();
  const { latitud, longitud } = ubicacion.punto;
  ubicacion.marca = L.circleMarker([latitud, longitud], {
    radius: 11,
    color: '#245a70',
    weight: 3,
    dashArray: '4 3',
    fillOpacity: 0.35,
    interactive: false,
  }).addTo(mapa);
  $('punto-elegido').textContent = 'Punto elegido: ' + latitud.toFixed(5) + ', ' + longitud.toFixed(5);
  $('guardar-ubicacion').disabled = false;
}
$('cancelar-ubicacion').onclick = () => {
  cerrarUbicacion();
  message('Selección cancelada. Se conserva la ubicación guardada.');
};
$('guardar-ubicacion').onclick = async () => {
  if (ocupado || !ubicacion?.punto) return;

  const { potrero, punto } = ubicacion;
  ocupado = true;
  $('guardar-ubicacion').disabled = true;
  $('cancelar-ubicacion').disabled = true;
  $('plot').disabled = true;
  let guardado = false;

  try {
    const token = (await api('/api/csrf')).token;
    await api('/api/potreros/' + potrero.id + '/ubicacion', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
      body: JSON.stringify({ version: potrero.version, ...punto }),
    });
    guardado = true;
    cerrarUbicacion();
    await cargar();
    message('Ubicación del potrero guardada.');
  } catch (e) {
    message(guardado ? 'Ubicación guardada. Recargá el mapa para ver el cambio.' : e.message);
  } finally {
    ocupado = false;
    $('guardar-ubicacion').disabled = !ubicacion?.punto;
    $('cancelar-ubicacion').disabled = false;
    $('plot').disabled = false;
  }
};
$('plot').onchange = () => {
  cerrarUbicacion();
  cancelarDibujo();
  mostrar();
  encuadrar();
};
$('fit').onclick = encuadrar;
$('base').onclick = () => {
  L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
    maxZoom: 19,
    attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
  })
    .on('tileerror', () =>
      message('No se pudo cargar parte del mapa base. Tus marcadores y la lista siguen disponibles.'),
    )
    .addTo(mapa);
  $('base').disabled = true;
};
$('draw').onclick = () => {
  if (ocupado) return;

  cerrarUbicacion();
  cancelarDibujo();
  dibujando = true;
  message('Marcá al menos tres vértices en orden. Después pulsá Terminar dibujo.');
};
mapa.on('click', (e) => {
  if (ocupado) return;
  if (ubicacion) {
    previsualizarUbicacion(e.latlng);
    return;
  }
  if (!dibujando) return;
  puntos.push([Number(e.latlng.lng.toFixed(7)), Number(e.latlng.lat.toFixed(7))]);
  if (trazo) mapa.removeLayer(trazo);
  trazo = L.polyline(
    puntos.map((p) => [p[1], p[0]]),
    { color: '#ad4229' },
  ).addTo(mapa);
  $('finish').disabled = puntos.length < 3;
});
$('finish').onclick = () => {
  if (puntos.length < 3) return;
  $('geometry').value = JSON.stringify({ type: 'Polygon', coordinates: [[...puntos, puntos[0]]] });
  dibujando = false;
  message('Revisá el límite y completá el motivo antes de guardarlo.');
};
$('cancel-draw').onclick = () => {
  cancelarDibujo();
  message('Dibujo sin guardar cancelado.');
};
function mostrarErrorMotivo(texto) {
  $('reason').setAttribute('aria-invalid', String(Boolean(texto)));
  $('reason-error').textContent = texto;
  $('reason-error').hidden = !texto;
}
function motivoValido(motivo) {
  return motivo.length >= 5 && motivo.length <= 300;
}
$('reason').oninput = () => {
  if (motivoValido($('reason').value.trim())) mostrarErrorMotivo('');
};
$('save').onclick = async () => {
  if (ocupado || ubicacion) return;
  const r = elegido();
  if (!r) return;

  const motivo = $('reason').value.trim();
  if (!motivoValido(motivo)) {
    mostrarErrorMotivo('Explicá el motivo del cambio en entre 5 y 300 caracteres.');
    $('reason').focus();
    return;
  }

  mostrarErrorMotivo('');
  ocupado = true;
  $('save').disabled = true;
  try {
    const token = (await api('/api/csrf')).token;
    await api('/api/potreros/' + r.potrero.id + '/limites', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
      body: JSON.stringify({
        version: r.potrero.version,
        geoJson: $('geometry').value,
        motivo,
      }),
    });
    cancelarDibujo();
    await cargar();
    message('Límite guardado. La geometría anterior permanece en el historial.');
  } catch (e) {
    message(e.message);
  } finally {
    ocupado = false;
    $('save').disabled = false;
  }
};
cargar()
  .then(encuadrar)
  .catch((e) => {
    message(e.message);
    if (e.message.includes('Ingresá')) {
      const a = nodo('a', 'Ingresar a SIGA ↗');
      a.href = '/Account/Login?ReturnUrl=%2Fmapa%2F';
      $('list').append(a);
    }
  });
