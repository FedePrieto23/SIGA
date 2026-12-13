import { guardar, leer, listar } from './campo-store.js';
const $ = (id) => document.getElementById(id),
  form = $('entry');
const valor = (name) => form.elements.namedItem(name).value;
const hoy = () => {
  const d = new Date();

  return new Date(d - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
};
const ahoraLocal = () => {
  const d = new Date();

  return new Date(d - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
};
const msg = (text) => {
  $('message').textContent = text;
};
const texto = (tag, value, cls) => {
  const el = document.createElement(tag);
  el.textContent = value;

  if (cls) el.className = cls;

  return el;
};
let uid = localStorage.getItem('siga.campo.cuenta'),
  catalogo = null,
  modo = 'evento',
  ocupado = false,
  guardando = false,
  ultimaUbicacion = null,
  fotos = [],
  recursos = [],
  cola = [];
let listoSinRed = false;
let temporizadorEnvio = null;
class ErrorApi extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

async function api(url, options = {}) {
  const controlador = new AbortController();
  const limite = setTimeout(() => controlador.abort(), location.protocol === 'https:' ? 90000 : 15000);

  try {
    let r;

    try {
      r = await fetch(url, { credentials: 'same-origin', ...options, signal: controlador.signal });
    } catch {
      throw new ErrorApi(0, 'Sin respuesta del servidor. Lo guardado sigue en este dispositivo.');
    }

    if (!r.ok) {
      if ([502, 503, 504].includes(r.status))
        throw new ErrorApi(
          r.status,
          'No se pudo conectar con la API de SIGA. Los pendientes siguen en este dispositivo.',
        );

      let d;

      try {
        d = await r.json();
      } catch {}

      throw new ErrorApi(
        r.status,
        r.status === 401
          ? 'Volvé a iniciar sesión para sincronizar.'
          : d?.mensaje ||
            Object.values(d?.errors || {})
              .flat()
              .join(' ') ||
            'No se pudo completar el envío.',
      );
    }

    if (r.status === 204) return null;

    try {
      return await r.json();
    } catch {
      throw new ErrorApi(0, 'SIGA no devolvió una respuesta válida. Los pendientes siguen guardados.');
    }
  } finally {
    clearTimeout(limite);
  }
}

const cuaderno = () =>
  catalogo?.campos.find((x) => String(x.cuaderno.campana.id) === $('campaign').value)?.cuaderno;

function conexion() {
  const online = navigator.onLine;
  $('connection').textContent = online
    ? 'Red disponible · revisá la confirmación de cada envío'
    : 'Sin red · podés seguir guardando en este dispositivo';
  $('connection').className = online ? 'online-mark' : 'offline-mark';
}

async function actualizarCatalogo(cambiarCuenta = false) {
  const actual = await api('/api/campo');

  if (!cambiarCuenta && uid && actual.usuarioId !== uid)
    throw new ErrorApi(
      403,
      'La sesión es de otra cuenta. Ingresá con la cuenta que guardó estos pendientes.',
    );

  uid = actual.usuarioId;
  catalogo = actual;
  await guardar('meta', { key: 'catalogo:' + uid, data: actual });
  localStorage.setItem('siga.campo.cuenta', uid);
  $('login').hidden = true;
  await mostrar();
}

async function mostrar() {
  if (!catalogo) {
    $('work').hidden = true;
    $('account').textContent =
      'Iniciá sesión y prepará los datos con conexión antes de la primera recorrida.';
    return;
  }

  $('account').textContent = 'Cuenta de trabajo: ' + catalogo.usuario;
  $('prepared').textContent =
    'Datos guardados el ' +
    new Date(catalogo.fechaUtc).toLocaleString('es-UY') +
    (listoSinRed ? ' · Pantalla disponible sin conexión.' : ' · Preparando la pantalla para abrir sin red…');
  const anterior = $('campaign').value;
  cola = (await listar()).filter((o) => o.usuarioId === uid).sort((a, b) => a.creado.localeCompare(b.creado));
  $('campaign').replaceChildren();

  for (const x of catalogo.campos.filter((x) => !x.cuaderno.campana.fechaCierre)) {
    $('campaign').add(
      new Option(
        x.empresa + ' / ' + x.cuaderno.potrero.nombre + ' / ' + x.cuaderno.campana.nombre,
        x.cuaderno.campana.id,
      ),
    );
  }
  if (anterior) $('campaign').value = anterior;

  $('work').hidden = !$('campaign').options.length;
  await llenarOpciones();
  await mostrarCola();
}

function restaurarOpcion(select, valor) {
  const opciones = [...select.options];

  if (opciones.some((o) => o.value === valor)) {
    select.value = valor;
    return;
  }
  if (!valor.startsWith('local:')) return;

  const operacion = cola.find((o) => o.id === valor.slice(6) && o.estado === 'enviado');
  const confirmado = String(operacion?.servidorId ?? '');

  if (opciones.some((o) => o.value === confirmado)) select.value = confirmado;
}

async function llenarOpciones() {
  const c = cuaderno();

  if (!c) return;

  $('tab-evento').hidden = !c.puedeRegistrar;
  $('tab-tarea').hidden = !c.puedeGestionar;
  $('day-costs').hidden = !c.puedeVerCostos;
  const elegida = $('task').value;
  $('task').replaceChildren(new Option('Elegí una tarea', ''));

  for (const t of c.tareas.filter(
    (t) => (c.puedeGestionar || t.asignadoUsuarioId === uid) && ['Pendiente', 'En curso'].includes(t.estado),
  ))
    $('task').add(new Option(t.tipo + ' · ' + t.responsable, t.id));
  for (const o of cola.filter(
    (o) =>
      o.tipo === 'Tarea' &&
      o.campanaId === c.campana.id &&
      o.estado !== 'sustituido' &&
      !c.tareas.some((t) => t.id === o.servidorId),
  ))
    $('task').add(new Option(o.body.tipo + ' · guardada en este dispositivo', 'local:' + o.id));
  restaurarOpcion($('task'), elegida);

  const origenElegido = $('origin').value;
  $('origin').replaceChildren(new Option('Trabajo sin evento previo', ''));

  for (const e of c.eventos.filter((e) => e.activo))
    $('origin').add(new Option('#' + e.id + ' · ' + e.tipo, e.id));
  for (const o of cola.filter(
    (o) =>
      o.tipo === 'Evento' && o.campanaId === c.campana.id && !c.eventos.some((e) => e.id === o.servidorId),
  ))
    $('origin').add(new Option(o.body.tipo + ' · guardado en este dispositivo', 'local:' + o.id));

  restaurarOpcion($('origin'), origenElegido);

  const cuentaElegida = $('assigned').value;
  $('assigned').replaceChildren(new Option('Registra administración o agronomía', ''));

  for (const u of c.usuarios) $('assigned').add(new Option(u.nombre + ' · ' + u.rol, u.id));
  if ([...$('assigned').options].some((o) => o.value === cuentaElegida)) $('assigned').value = cuentaElegida;
  if (!c.puedeRegistrar && modo === 'evento') modo = 'jornada';
  if (!c.puedeGestionar && modo === 'tarea') modo = c.puedeRegistrar ? 'evento' : 'jornada';

  cambiarModo(modo);
}

function cambiarModo(nuevo) {
  modo = nuevo;

  for (const [key, id] of [
    ['evento', 'event-form'],
    ['tarea', 'task-form'],
    ['jornada', 'day-form'],
  ]) {
    const visible = key === modo;
    $(id).hidden = !visible;
    $(id)
      .querySelectorAll('input,select,textarea,button')
      .forEach((e) => (e.disabled = !visible));
    $('tab-' + key).setAttribute('aria-pressed', String(visible));
  }

  $('day-costs')
    .querySelectorAll('input,select')
    .forEach((e) => (e.disabled = modo !== 'jornada' || !cuaderno()?.puedeVerCostos));
  dibujarRecursos();
}

for (const tipo of ['evento', 'tarea', 'jornada']) $('tab-' + tipo).onclick = () => cambiarModo(tipo);

$('campaign').onchange = () => {
  fotos = [];
  recursos = [];
  dibujarFotos();
  llenarOpciones();
};

function restablecer() {
  form.reset();
  form.elements.namedItem('occurred').value = ahoraLocal();

  for (const name of ['planned', 'day']) form.elements.namedItem(name).value = hoy();

  fotos = [];
  recursos = [];
  dibujarFotos();
  llenarOpciones();
}

function campoFoto(legend, value, type = 'text') {
  const label = texto('label', legend);
  const input = document.createElement('input');
  input.type = type;
  input.value = value ?? '';
  label.append(input);
  return { label, input };
}

function dibujarFotos() {
  $('photos').replaceChildren();

  for (const f of fotos) {
    const box = document.createElement('fieldset');
    box.append(texto('legend', 'Captura · ' + f.nombre));
    const preview = document.createElement('img');
    preview.src = 'data:' + f.mime + ';base64,' + f.base64;
    preview.alt = 'Foto pendiente: ' + f.nombre;
    box.append(preview);

    for (const [label, key, type] of [
      ['Autor de captura', 'autorCaptura', 'text'],
      ['Fecha de captura, si se conoce', 'fechaLocal', 'datetime-local'],
      ['Latitud de captura', 'latitud', 'number'],
      ['Longitud de captura', 'longitud', 'number'],
      ['Origen de los datos', 'origenDatos', 'text'],
    ]) {
      const e = campoFoto(label, f[key], type);

      if (type === 'number') e.input.step = 'any';

      e.input.oninput = () => (f[key] = e.input.value);
      box.append(e.label);
    }

    const quitar = texto('button', 'Quitar del borrador sin guardar', 'text-button');
    quitar.type = 'button';
    quitar.onclick = () => {
      fotos = fotos.filter((x) => x !== f);
      dibujarFotos();
    };
    box.append(quitar);
    $('photos').append(box);
  }
}

async function agregarFotos(files, camara) {
  try {
    if (fotos.length + files.length > 3) throw Error('Adjuntá hasta tres fotos.');

    const nuevas = [];

    for (const file of files) {
      if (file.size > 5_000_000 || !['image/jpeg', 'image/png', 'image/webp'].includes(file.type))
        throw Error('Usá JPEG, PNG o WebP de hasta 5 MB.');

      const base64 = await new Promise((resolve, reject) => {
        const r = new FileReader();
        r.onload = () => resolve(r.result.split(',')[1]);
        r.onerror = () => reject(Error('No se pudo leer la foto.'));
        r.readAsDataURL(file);
      });
      const gps =
        camara && ultimaUbicacion && Date.now() - ultimaUbicacion.hora < 300000 ? ultimaUbicacion : null;
      nuevas.push({
        nombre: file.name,
        mime: file.type,
        base64,
        autorCaptura: camara ? catalogo.usuario : 'No identificado',
        fechaLocal: camara ? ahoraLocal() : '',
        latitud: gps?.latitud ?? '',
        longitud: gps?.longitud ?? '',
        origenDatos: camara
          ? 'Cámara; datos declarados al registrar'
          : 'Galería; datos declarados manualmente',
      });
    }

    fotos.push(...nuevas);
    dibujarFotos();
  } catch (e) {
    msg(e.message);
  }
}

$('camera').onchange = (e) => agregarFotos([...e.target.files], true);
$('gallery').onchange = (e) => agregarFotos([...e.target.files], false);
$('gps').onclick = () => {
  if (!navigator.geolocation) {
    msg('Este navegador no permite ubicación. Podés ingresarla manualmente.');
    return;
  }

  navigator.geolocation.getCurrentPosition(
    (pos) => {
      ultimaUbicacion = { latitud: pos.coords.latitude, longitud: pos.coords.longitude, hora: Date.now() };
      form.elements.namedItem('lat').value = ultimaUbicacion.latitud;
      form.elements.namedItem('lon').value = ultimaUbicacion.longitud;
      msg('Ubicación actual incorporada al evento. Las fotos mantienen su propia ubicación de captura.');
    },
    () => msg('No se obtuvo ubicación. Podés dejar ambas coordenadas vacías o ingresarlas manualmente.'),
    { enableHighAccuracy: true, timeout: 15000, maximumAge: 0 },
  );
};

function dibujarRecursos() {
  $('resources').replaceChildren();

  for (const r of recursos) {
    const box = document.createElement('fieldset');
    box.disabled = modo !== 'jornada';
    box.append(texto('legend', 'Recurso utilizado'));
    const clase = document.createElement('select');

    for (const item of ['Insumo', 'Maquinaria']) clase.add(new Option(item, item));

    clase.value = r.clase;
    clase.onchange = () => (r.clase = clase.value);
    const label = texto('label', 'Clase');
    label.append(clase);
    box.append(label);

    for (const [title, key, type] of [
      ['Nombre o identificación', 'nombre', 'text'],
      ['Cantidad', 'cantidad', 'number'],
      ['Unidad', 'unidad', 'text'],
      ['Costo por unidad', 'costoUnitario', 'number'],
    ]) {
      if (key === 'costoUnitario' && !cuaderno()?.puedeVerCostos) continue;

      const e = campoFoto(title, r[key], type);
      e.input.required = true;

      if (type === 'number') {
        e.input.step = '0.0001';
        e.input.min = key === 'cantidad' ? '0.0001' : '0';
      }

      e.input.oninput = () => (r[key] = type === 'number' ? Number(e.input.value) : e.input.value);
      box.append(e.label);
    }

    const quitar = texto('button', 'Quitar del borrador', 'text-button');
    quitar.type = 'button';
    quitar.onclick = () => {
      recursos = recursos.filter((x) => x !== r);
      dibujarRecursos();
    };
    box.append(quitar);
    $('resources').append(box);
  }
}

$('add-resource').onclick = () => {
  recursos.push({ clase: 'Insumo', nombre: '', cantidad: 1, unidad: '', costoUnitario: 0 });
  dibujarRecursos();
};
form.onsubmit = async (e) => {
  e.preventDefault();

  if (guardando || !catalogo) return;

  guardando = true;
  $('save').disabled = true;

  try {
    const c = cuaderno();

    if (!c) throw Error('Elegí una campaña.');

    const id = crypto.randomUUID();
    let body,
      path,
      tipo,
      origenOperacionId = null,
      tareaOperacionId = null;

    if (modo === 'evento') {
      tipo = 'Evento';
      path = '/api/campanas/' + c.campana.id + '/eventos';
      const lat = valor('lat'),
        lon = valor('lon');

      if (Boolean(lat) !== Boolean(lon))
        throw Error('Ingresá las dos coordenadas del evento o dejalas vacías.');

      body = {
        operacionId: id,
        tipo: valor('eventType').trim(),
        descripcion: valor('eventDescription').trim(),
        fechaOcurrencia: new Date(valor('occurred')).toISOString(),
        latitud: lat ? Number(lat) : null,
        longitud: lon ? Number(lon) : null,
        fotos: fotos.map((f) => ({
          base64: f.base64,
          autorCaptura: f.autorCaptura.trim() || 'No identificado',
          fechaCaptura: f.fechaLocal ? new Date(f.fechaLocal).toISOString() : null,
          latitud: f.latitud === '' ? null : Number(f.latitud),
          longitud: f.longitud === '' ? null : Number(f.longitud),
          origenDatos: f.origenDatos,
        })),
      };
    } else if (modo === 'tarea') {
      tipo = 'Tarea';
      path = '/api/campanas/' + c.campana.id + '/tareas';
      const origin = $('origin').value;
      origenOperacionId = origin.startsWith('local:') ? origin.slice(6) : null;
      body = {
        operacionId: id,
        tipo: valor('taskType').trim(),
        descripcion: valor('taskDescription').trim(),
        fechaPrevista: valor('planned'),
        eventoId: origenOperacionId ? null : Number(origin) || null,
        responsable: valor('responsible').trim(),
        externa: form.elements.namedItem('external').checked,
        asignadoUsuarioId: $('assigned').value || null,
      };
    } else {
      tipo = 'Jornada';
      const selected = $('task').value;
      tareaOperacionId = selected.startsWith('local:') ? selected.slice(6) : null;
      const t = c.tareas.find((t) => String(t.id) === selected);

      if (!t && !tareaOperacionId) throw Error('Elegí una tarea.');

      path = t ? '/api/tareas/' + t.id + '/jornadas' : null;
      body = {
        operacionId: id,
        versionTarea: t?.version || null,
        fecha: valor('day'),
        ejecutor: valor('executor').trim(),
        trabajoRealizado: valor('workDone').trim(),
        costoTrabajo: c.puedeVerCostos ? Number(valor('labor')) : 0,
        moneda: valor('currency') || 'UYU',
        recursos: recursos.map((r) => ({ ...r, costoUnitario: c.puedeVerCostos ? r.costoUnitario : 0 })),
      };
    }

    await guardar('operaciones', {
      id,
      usuarioId: uid,
      campanaId: c.campana.id,
      campana: c.campana.nombre,
      potrero: c.potrero.nombre,
      tipo,
      path,
      body,
      origenOperacionId,
      tareaOperacionId,
      estado: 'pendiente',
      creado: new Date().toISOString(),
      intentos: 0,
      error: null,
    });
    restablecer();
    await mostrar();
    msg('Guardado en este dispositivo, incluidas las fotos. Pendiente de confirmación del servidor.');
    programarEnvio(1500);
  } catch (error) {
    msg('No se confirmó el guardado: ' + error.message + ' El formulario sigue disponible.');
  } finally {
    guardando = false;
    $('save').disabled = false;
  }
};

async function mostrarCola() {
  cola = (await listar()).filter((o) => o.usuarioId === uid).sort((a, b) => a.creado.localeCompare(b.creado));
  const pendientes = cola.filter((o) => o.estado !== 'enviado');
  $('pending-count').textContent = pendientes.length + ' sin confirmar';
  $('queue').replaceChildren();

  if (!cola.length) $('queue').append(texto('p', 'Todavía no guardaste registros en este dispositivo.'));
  for (const o of [...cola].reverse()) {
    const item = document.createElement('article');
    item.className = 'queue-entry';
    item.append(
      texto(
        'div',
        o.estado === 'enviado'
          ? 'RECIBIDO POR EL SERVIDOR'
          : o.estado === 'conflicto'
            ? 'REQUIERE REVISIÓN'
            : 'GUARDADO LOCAL · PENDIENTE',
        'queue-status',
      ),
      texto('h3', o.tipo + ' · ' + o.campana),
      texto('p', o.body.descripcion || o.body.trabajoRealizado),
      texto('small', o.potrero + ' · guardado ' + new Date(o.creado).toLocaleString('es-UY')),
    );

    if (o.error) item.append(texto('p', o.error));
    if (o.servidorId) item.append(texto('small', 'Registro confirmado #' + o.servidorId));

    const details = document.createElement('details');
    details.append(texto('summary', 'Ver lo conservado en el dispositivo'));

    if (o.body.fechaOcurrencia)
      details.append(texto('p', 'Ocurrencia: ' + new Date(o.body.fechaOcurrencia).toLocaleString('es-UY')));
    if (o.body.fecha)
      details.append(texto('p', 'Fecha de trabajo: ' + o.body.fecha + ' · ' + o.body.ejecutor));
    if (o.body.tipo) details.append(texto('p', 'Tipo: ' + o.body.tipo));
    for (const r of o.body.recursos || [])
      details.append(texto('p', r.clase + ': ' + r.nombre + ' · ' + r.cantidad + ' ' + r.unidad));
    for (const f of o.body.fotos || []) {
      const img = document.createElement('img');
      img.className = 'queue-photo';
      img.src = 'data:image/jpeg;base64,' + f.base64;
      img.alt = 'Foto conservada en el dispositivo';
      details.append(
        img,
        texto(
          'p',
          'Capturó: ' +
            f.autorCaptura +
            ' · ' +
            (f.fechaCaptura || 'Fecha no informada') +
            ' · ' +
            f.origenDatos,
        ),
      );
    }

    item.append(details);

    if (o.estado === 'conflicto' && o.tipo === 'Jornada') {
      const btn = texto('button', 'Revisar con la tarea actual', 'button secondary');
      btn.onclick = () => revisarJornada(o);
      item.append(btn);
    }

    $('queue').append(item);
  }
}

async function revisarJornada(o) {
  try {
    const recibida = await api('/api/operaciones/' + o.id);

    if (recibida.recibida) {
      o.servidorId = idConfirmado(recibida);
      o.estado = 'enviado';
      o.error = null;
      await guardar('operaciones', o);
      await mostrarCola();
      return;
    }

    const c = await api('/api/campanas/' + o.campanaId + '/cuaderno');
    const id = Number(o.path?.split('/')[3]);
    const t = c.tareas.find((t) => t.id === id);

    if (!t || c.campana.fechaCierre || !['Pendiente', 'En curso'].includes(t.estado))
      throw Error(
        'La campaña o la tarea no admite ejecución. El registro local se conserva; revisá el caso con el responsable.',
      );
    if (
      !confirm(
        'La tarea actual es ' +
          t.tipo +
          ', de ' +
          t.responsable +
          ', en estado ' +
          t.estado +
          '. Tu jornada conserva fecha, ejecutor y recursos. ¿Querés usar esta versión actual y reintentar?',
      )
    )
      return;

    o.revisiones = [
      ...(o.revisiones || []),
      { fecha: new Date().toISOString(), versionAnterior: o.body.versionTarea, versionNueva: t.version },
    ];
    o.body.versionTarea = t.version;
    o.estado = 'pendiente';
    o.error = null;
    await guardar('operaciones', o);
    await mostrarCola();
    msg('Versión revisada. Se intentará enviar automáticamente.');
    programarEnvio(1500);
  } catch (e) {
    msg(e.message);
  }
}

function idConfirmado(respuesta) {
  if (!Number.isInteger(respuesta?.id) || respuesta.id <= 0)
    throw new ErrorApi(
      0,
      'SIGA no confirmó el identificador del registro. Se conserva el pendiente; reintentá la sincronización.',
    );

  return respuesta.id;
}

function falloTemporal(codigo) {
  return codigo === 0 || codigo === 408 || codigo === 429 || codigo >= 500;
}

function programarEnvio(pausa = 12000) {
  if (temporizadorEnvio !== null) return;

  temporizadorEnvio = setTimeout(() => {
    temporizadorEnvio = null;
    sincronizar();
  }, pausa);
}

async function sincronizar(manual = false) {
  if (!uid) return;
  if (ocupado || guardando) {
    programarEnvio(1500);
    return;
  }

  clearTimeout(temporizadorEnvio);
  temporizadorEnvio = null;
  ocupado = true;
  $('sync').disabled = true;
  $('prepare').disabled = true;
  let reintentar = false;

  try {
    const pendientes = (await listar())
      .filter((o) => o.usuarioId === uid && o.estado === 'pendiente')
      .sort((a, b) => a.creado.localeCompare(b.creado));

    if (!pendientes.length) {
      if (manual)
        msg('No hay envíos disponibles para reintentar. Revisá los registros que requieran atención.');
      return;
    }

    const sesion = await api('/api/campo');

    if (sesion.usuarioId !== uid)
      throw new ErrorApi(
        403,
        'Los pendientes pertenecen a otra cuenta. Ingresá con la cuenta que los guardó.',
      );

    const token = (await api('/api/csrf')).token;

    for (const o of pendientes) {
      try {
        const recibido = await api('/api/operaciones/' + o.id);

        if (recibido.recibida) {
          o.servidorId = idConfirmado(recibido);
          o.estado = 'enviado';
          o.error = null;
          await guardar('operaciones', o);
          continue;
        }
        if (o.origenOperacionId) {
          const origen = await leer('operaciones', o.origenOperacionId);

          if (origen?.estado !== 'enviado') {
            o.error = 'Primero debe confirmarse el evento de origen.';
            await guardar('operaciones', o);
            continue;
          }

          o.body.eventoId = origen.servidorId;
        }
        if (o.tareaOperacionId && !o.path) {
          const padre = await leer('operaciones', o.tareaOperacionId);

          if (padre?.estado !== 'enviado') {
            o.error = 'Primero debe confirmarse la tarea guardada en este dispositivo.';
            await guardar('operaciones', o);
            continue;
          }

          const c = await api('/api/campanas/' + o.campanaId + '/cuaderno');
          const t = c.tareas.find((t) => t.id === padre.servidorId);

          if (!t) throw new ErrorApi(404, 'La tarea ya no está en tus accesos.');

          o.path = '/api/tareas/' + t.id + '/jornadas';
          o.body.versionTarea = t.version;
        }

        o.intentos++;
        await guardar('operaciones', o);
        const result = await api(o.path, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
          body: JSON.stringify(o.body),
        });
        o.servidorId = idConfirmado(result);
        o.estado = 'enviado';
        o.error = null;
        await guardar('operaciones', o);
      } catch (e) {
        o.error = e.message;
        const temporal = falloTemporal(e.status);
        o.estado = temporal || e.status === 401 ? 'pendiente' : 'conflicto';
        await guardar('operaciones', o);

        if (temporal) {
          reintentar = true;
          break;
        }
        if (e.status === 401) {
          $('login').hidden = false;
          break;
        }
      }
    }
    try {
      await actualizarCatalogo();
    } catch {}

    await mostrarCola();
    const restantes = cola.filter((o) => o.estado !== 'enviado').length;
    msg(
      restantes
        ? restantes +
            ' registro(s) sin confirmar. Revisá el motivo en Tu registro de envíos. Los datos siguen guardados en este dispositivo.'
        : 'No quedan registros sin confirmar. Los recibidos ya están disponibles en SIGA.',
    );
  } catch (e) {
    if (e.status === 401) $('login').hidden = false;
    reintentar = falloTemporal(e.status);
    msg(e.message);
  } finally {
    ocupado = false;
    $('sync').disabled = false;
    $('prepare').disabled = false;
    conexion();

    if (reintentar) programarEnvio();
  }
}

$('prepare').onclick = async () => {
  try {
    await actualizarCatalogo(true);
    msg('Datos de la cuenta actual guardados para la recorrida.');
    if (cola.some((o) => o.estado === 'pendiente')) programarEnvio(1500);
  } catch (e) {
    if (e.status === 401) $('login').hidden = false;

    msg(e.message);
  }
};
$('sync').onclick = () => sincronizar(true);
window.addEventListener('offline', conexion);
window.addEventListener('online', () => {
  conexion();
  programarEnvio();
});

async function iniciar() {
  conexion();

  if (!('serviceWorker' in navigator) || !window.isSecureContext) {
    msg(
      'La apertura sin conexión requiere HTTPS o localhost. El guardado se habilita al preparar una dirección compatible.',
    );
    $('work').hidden = true;
    return;
  }
  try {
    await navigator.serviceWorker.register('/campo/sw.js');
    navigator.serviceWorker.ready
      .then(() => {
        listoSinRed = true;
        mostrar();
      })
      .catch(() => {});

    if (uid) {
      const local = await leer('meta', 'catalogo:' + uid);
      catalogo = local?.data || null;
    }
    try {
      await actualizarCatalogo(true);
    } catch (e) {
      if (e.status === 401) {
        catalogo = null;
        uid = null;
        localStorage.removeItem('siga.campo.cuenta');
        $('login').hidden = false;
        msg(e.message);
      } else msg(e.message);

      await mostrar();
    }

    restablecer();
    if (cola.some((o) => o.estado === 'pendiente')) programarEnvio(1500);
  } catch (e) {
    msg('No se pudo preparar el almacenamiento: ' + e.message);
  }
}

iniciar();
