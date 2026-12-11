import { useEffect, useRef, useState } from 'react';
import { AppState, Image, Platform, Text, TextInput, View } from 'react-native';
import NetInfo from '@react-native-community/netinfo';
import * as Crypto from 'expo-crypto';
import * as ImagePicker from 'expo-image-picker';
import * as Location from 'expo-location';
import { ImageManipulator, SaveFormat } from 'expo-image-manipulator';
import { pedir, falloTemporal } from './api';
import { fechaPrevista } from './MisTareas';
import { confirmarPendiente, guardarPendiente, leerPendientes } from './campoLocal';

const etiquetasEnvio = {
  enviando: 'Enviando',
  guardado: 'Guardado en este dispositivo',
  sinConexion: 'No se puede conectar a SIGA · guardado sin conexión',
  sincronizado: 'Enviado · pendiente sincronizado y confirmado por SIGA',
  enviado: 'Enviado · confirmado por SIGA',
  revision: 'Para revisar',
  vacio: 'Sin pendientes',
};

function FotoPendiente({ base64, estilos }) {
  const [falloVista, setFalloVista] = useState(false);

  if (!base64) return <Text style={estilos.detalle}>Este pendiente no tiene una foto adjunta.</Text>;

  return (
    <View style={estilos.lista}>
      <Text style={estilos.detalle}>
        {falloVista ? 'Foto guardada. Vista previa no disponible.' : 'Foto guardada en este dispositivo.'}
      </Text>
      {!falloVista && (
        <Image
          accessibilityLabel="Foto pendiente"
          source={{ uri: 'data:image/jpeg;base64,' + base64 }}
          style={{ height: 72, width: 100 }}
          resizeMode="contain"
          onError={() => setFalloVista(true)}
        />
      )}
    </View>
  );
}

export default function Observacion({
  sesion,
  campana,
  destino,
  detalleOffline,
  alPrepararTarea,
  visible,
  alVencer,
  alActualizar,
  alResumen,
  Actualizar,
  estadoTareas,
  Boton,
  estilos,
}) {
  const [borradores, setBorradores] = useState({});
  const borrador = borradores[campana?.id] ?? {};
  const tareaAbierta = campana ? (destino ?? borrador.tareaAbierta) : null;
  const trabajo = borrador.trabajos?.[tareaAbierta?.id] ?? '';
  const descripcion = borrador.descripcion ?? '';
  const foto = borrador.foto ?? null;
  const ubicacion = borrador.ubicacion ?? null;

  function cambiarBorrador(cambios) {
    if (!campana) return;

    setBorradores((actuales) => ({
      ...actuales,
      [campana.id]: { ...actuales[campana.id], ...cambios },
    }));
  }

  function setTrabajo(valor) {
    if (!campana || !tareaAbierta) return;

    setBorradores((actuales) => ({
      ...actuales,
      [campana.id]: {
        ...actuales[campana.id],
        trabajos: { ...actuales[campana.id]?.trabajos, [tareaAbierta.id]: valor },
      },
    }));
  }

  const setDescripcion = (valor) => cambiarBorrador({ descripcion: valor });
  const setFoto = (valor) => cambiarBorrador({ foto: valor });
  const setUbicacion = (valor) => cambiarBorrador({ ubicacion: valor });
  const setTareaAbierta = (valor) => cambiarBorrador({ tareaAbierta: valor });
  const [pendientes, setPendientes] = useState([]);
  const [colaCargada, setColaCargada] = useState(false);
  const [enviadosSesion, setEnviadosSesion] = useState(0);
  const [aviso, setAviso] = useState('');
  const [error, setError] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const [revision, setRevision] = useState(null);
  const [sincronizando, setSincronizando] = useState(false);
  const [estadoEnvio, setEstadoEnvio] = useState('vacio');
  const actuando = useRef(false);
  const otraPasada = useRef(false);
  const enviando = useRef(false);
  const reintento = useRef(null);
  const montado = useRef(false);
  const nuevos = useRef(new Set());
  const tarea = campana?.tareas?.find((actual) => actual.id === tareaAbierta?.id);
  const tareaRetirada = tareaAbierta && !tarea;
  const accesoRevocado = [400, 403, 404, 409].includes(estadoTareas?.codigo);
  const jornadaBloqueada = tareaRetirada || accesoRevocado;
  const motivoRetiro =
    campana?.tareaNoDisponible?.id === tareaAbierta?.id ? campana?.tareaNoDisponible?.motivo : null;

  function sincronizar(ahora = false) {
    if (!montado.current || (!ahora && reintento.current)) return;
    if (enviando.current) {
      otraPasada.current = true;
      return;
    }

    clearTimeout(reintento.current);
    reintento.current = null;
    enviando.current = true;
    setSincronizando(true);
    (async () => {
      const lista = await leerPendientes(sesion.id);
      setPendientes(lista);
      setColaCargada(true);
      const enviables = lista.filter((pendiente) => !pendiente.revision);

      if (!enviables.length) {
        setEstadoEnvio((actual) =>
          lista.length ? 'revision' : ['sincronizado', 'enviado'].includes(actual) ? actual : 'vacio',
        );
        return;
      }

      setEstadoEnvio('enviando');
      setAviso('');
      setError('');
      let enviados = 0;
      let jornadas = 0;
      let recuperados = 0;

      for (const pendiente of enviables) {
        if (!montado.current) return;

        const ruta = pendiente.tareaId
          ? `/api/movil/tareas/${pendiente.tareaId}/jornadas`
          : `/api/movil/campanas/${pendiente.campanaId}/observaciones`;
        const version = pendiente.versionConfirmada;
        const datos = version ? { jornada: pendiente.datos, versionConfirmada: version } : pendiente.datos;

        try {
          const respuesta = await pedir(version ? ruta + '/reenvio' : ruta, { token: sesion.token, datos });

          if (!Number.isInteger(respuesta?.id) || respuesta.id <= 0)
            throw new Error('SIGA todavía no confirmó el registro.', { cause: 0 });
        } catch (e) {
          nuevos.current.delete(pendiente.datos.operacionId);

          if (e.cause === 401 || falloTemporal(e.cause) || !Number.isInteger(e.cause)) throw e;

          const retenido = { ...pendiente, versionConfirmada: null, revision: e.message };
          await guardarPendiente(sesion.id, retenido);
          setPendientes((actuales) =>
            actuales.map((p) => (p.datos.operacionId === retenido.datos.operacionId ? retenido : p)),
          );
          continue;
        }

        await confirmarPendiente(sesion.id, pendiente.datos.operacionId);
        enviados++;
        setEnviadosSesion((cantidad) => cantidad + 1);

        if (!nuevos.current.delete(pendiente.datos.operacionId)) recuperados++;
        if (pendiente.tareaId) jornadas++;

        setPendientes((actuales) =>
          actuales.filter((p) => p.datos.operacionId !== pendiente.datos.operacionId),
        );
      }

      setEstadoEnvio(enviados ? (recuperados ? 'sincronizado' : 'enviado') : 'revision');

      if (jornadas) setAviso('Actualizá las tareas antes de registrar otra jornada.');
    })()
      .catch((e) => {
        if (!montado.current) return;
        if (e.cause === 401) alVencer();
        else if (falloTemporal(e.cause)) {
          nuevos.current.clear();
          setEstadoEnvio('sinConexion');
          setAviso(
            'Los pendientes siguen en el dispositivo. SIGA reintentará automáticamente mientras la app esté abierta.',
          );
          reintento.current = setTimeout(() => {
            reintento.current = null;
            sincronizar();
          }, 12000);
        } else {
          setEstadoEnvio('guardado');
          setError(e.message);
        }
      })
      .finally(() => {
        enviando.current = false;

        if (!montado.current) return;

        setSincronizando(false);

        if (otraPasada.current) {
          otraPasada.current = false;
          if (!reintento.current) sincronizar();
        }
      });
  }

  useEffect(() => {
    montado.current = true;
    sincronizar();
    const cancelar = NetInfo.addEventListener((red) => {
      if (red.isConnected && !reintento.current) sincronizar();
    });
    const alVolver = AppState.addEventListener('change', (estado) => {
      if (estado === 'active' && !reintento.current) sincronizar();
    });

    return () => {
      montado.current = false;
      cancelar();
      alVolver.remove();
      clearTimeout(reintento.current);
      reintento.current = null;
    };
  }, [sesion.id, sesion.token]);

  useEffect(() => {
    alResumen({ pendientes: colaCargada ? pendientes.length : null, enviados: enviadosSesion });
  }, [colaCargada, pendientes.length, enviadosSesion, alResumen]);

  async function actuar(accion) {
    if (actuando.current) return;

    actuando.current = true;
    setOcupado(true);
    setError('');
    setAviso('');

    try {
      await accion();
    } catch (e) {
      if (e.cause === 401) alVencer();
      else setError(e.message);
    } finally {
      actuando.current = false;
      setOcupado(false);
    }
  }

  function tomarFoto() {
    actuar(async () => {
      const web = Platform.OS === 'web';

      if (!web) {
        const permiso = await ImagePicker.requestCameraPermissionsAsync();

        if (!permiso.granted) throw new Error('Habilitá la cámara para sacar la foto.');
      }

      const resultado = web
        ? await ImagePicker.launchImageLibraryAsync({ mediaTypes: ['images'] })
        : await ImagePicker.launchCameraAsync({ mediaTypes: ['images'] });

      if (resultado.canceled) return;

      const fecha = new Date().toISOString();
      const imagen = resultado.assets[0];
      const editor = ImageManipulator.manipulate(imagen.uri);

      if (Math.max(imagen.width, imagen.height) > 1280)
        editor.resize(imagen.width > imagen.height ? { width: 1280 } : { height: 1280 });

      const render = await editor.renderAsync();
      const jpg = await render.saveAsync({ format: SaveFormat.JPEG, compress: 0.7, base64: true });

      if (!jpg.base64 || jpg.base64.length > 900000)
        throw new Error('La imagen supera el tamaño de guardado local. Elegí otra foto.');

      setFoto({ uri: jpg.uri, base64: jpg.base64, fechaCaptura: web ? null : fecha, camara: !web });
    });
  }

  function tomarUbicacion() {
    actuar(async () => {
      const permiso = await Location.requestForegroundPermissionsAsync();

      if (!permiso.granted) throw new Error('Habilitá la ubicación para registrar el punto.');

      const pos = await Location.getCurrentPositionAsync({ accuracy: Location.Accuracy.Balanced });
      setUbicacion({ latitud: pos.coords.latitude, longitud: pos.coords.longitude });
    });
  }

  function guardar() {
    actuar(async () => {
      if (!campana || descripcion.trim().length < 5 || !foto || !ubicacion)
        throw new Error('Completá la descripción, la foto y la ubicación.');

      const nuevo = {
        campanaId: campana.id,
        campana: campana.campana,
        potreroId: campana.potreroId,
        potrero: campana.potrero,
        datos: {
          operacionId: Crypto.randomUUID(),
          tipo: 'Observación',
          descripcion: descripcion.trim(),
          fechaOcurrencia: new Date().toISOString(),
          ...ubicacion,
          fotos: [
            {
              base64: foto.base64,
              fechaCaptura: foto.fechaCaptura,
              autorCaptura: foto.camara ? sesion.correo : 'No identificado',
              origenDatos: foto.camara
                ? 'Cámara móvil; GPS indicado durante el registro'
                : 'Archivo; captura sin metadatos verificados',
              ...(foto.camara ? ubicacion : {}),
            },
          ],
        },
      };
      await guardarPendiente(sesion.id, nuevo);
      nuevos.current.add(nuevo.datos.operacionId);
      setPendientes((actuales) => [...actuales, nuevo]);
      setDescripcion('');
      setFoto(null);
      setUbicacion(null);
      setEstadoEnvio('guardado');
      sincronizar();
    });
  }

  function guardarJornada() {
    if (estadoTareas?.pendiente || jornadaBloqueada) return;

    actuar(async () => {
      if (!campana || !tarea || trabajo.trim().length < 5)
        throw new Error('Describí el trabajo realizado en al menos cinco caracteres.');

      const actuales = await leerPendientes(sesion.id);

      if (actuales.some((p) => p.tareaId === tarea.id))
        throw new Error('Esta tarea ya tiene una jornada pendiente. Sincronizala antes de registrar otra.');

      const ahora = new Date();
      const partes = new Intl.DateTimeFormat('en-CA', {
        timeZone: 'America/Montevideo',
        year: 'numeric',
        month: '2-digit',
        day: '2-digit',
      }).formatToParts(ahora);
      const parte = (tipo) => partes.find((p) => p.type === tipo).value;
      const fecha = `${parte('year')}-${parte('month')}-${parte('day')}`;
      const jornada = {
        campanaId: campana.id,
        campana: campana.campana,
        tareaId: tarea.id,
        creado: ahora.toISOString(),
        datos: {
          operacionId: Crypto.randomUUID(),
          versionTarea: tarea.version,
          fecha,
          ejecutor: sesion.correo,
          trabajoRealizado: trabajo.trim(),
        },
      };
      await guardarPendiente(sesion.id, jornada);
      nuevos.current.add(jornada.datos.operacionId);
      setPendientes((p) => [...p, jornada]);
      setTrabajo('');
      setTareaAbierta(null);
      setEstadoEnvio('guardado');
      sincronizar();
    });
  }

  function reintentarObservacion(pendiente) {
    actuar(async () => {
      const reenvio = { ...pendiente, revision: null };
      await guardarPendiente(sesion.id, reenvio);
      setPendientes((actuales) =>
        actuales.map((p) => (p.datos.operacionId === reenvio.datos.operacionId ? reenvio : p)),
      );
      setEstadoEnvio('guardado');
      sincronizar();
    });
  }

  function consultarJornada(pendiente) {
    actuar(async () => {
      setRevision(null);
      const operacion = pendiente.datos.operacionId;
      const estado = await pedir(`/api/movil/tareas/${pendiente.tareaId}/jornadas/pendientes/${operacion}`, {
        token: sesion.token,
      });

      if (estado.estado === 'Recibida') {
        await confirmarPendiente(sesion.id, operacion);
        setEnviadosSesion((cantidad) => cantidad + 1);
        setPendientes((actuales) => actuales.filter((p) => p.datos.operacionId !== operacion));
        setEstadoEnvio('sincronizado');
        setAviso('La jornada ya figura en SIGA.');
        return;
      }
      if (estado.estado === 'Bloqueada') {
        const retenido = { ...pendiente, revision: estado.mensaje };
        await guardarPendiente(sesion.id, retenido);
        setPendientes((actuales) => actuales.map((p) => (p.datos.operacionId === operacion ? retenido : p)));
      }

      setRevision({ operacion, ...estado });
    });
  }

  function confirmarJornada(pendiente) {
    actuar(async () => {
      if (revision?.operacion !== pendiente.datos.operacionId || revision.estado !== 'Disponible') return;

      const reenvio = { ...pendiente, revision: null, versionConfirmada: revision.version };
      await guardarPendiente(sesion.id, reenvio);
      setRevision(null);
      setPendientes((actuales) =>
        actuales.map((p) => (p.datos.operacionId === reenvio.datos.operacionId ? reenvio : p)),
      );
      setEstadoEnvio('guardado');
      sincronizar();
    });
  }

  if (!visible) return null;

  return (
    <View style={estilos.lista}>
      {campana && (
        <View style={estilos.campanaCard}>
          <Text style={estilos.antetitulo}>CAMPAÑA ACTIVA</Text>
          <Text style={estilos.detalle}>
            {campana.establecimiento} · {campana.potrero}
          </Text>
          <Text accessibilityRole="header" style={estilos.subtitulo}>
            {campana.campana}
          </Text>
        </View>
      )}
      {destino && (
        <View style={estilos.panel}>
          <Text style={estilos.antetitulo}>{destino.estado?.toUpperCase()}</Text>
          <Text accessibilityRole="header" style={estilos.subtitulo}>
            {destino.tipo}
          </Text>
          <Text style={estilos.detalle}>Fecha prevista: {fechaPrevista(destino.fechaPrevista)}</Text>
          <Text style={estilos.detalle}>
            {destino.campana} · {destino.potrero}
          </Text>
          {detalleOffline && (
            <Text style={estilos.detalle}>Detalle guardado · puede estar desactualizado.</Text>
          )}
          {!campana && (
            <>
              <Text style={estilos.detalle}>{destino.descripcion}</Text>
              <Text style={estilos.detalle}>
                Detalle de la última lista guardada. Conectate a SIGA para preparar esta campaña antes de
                registrar una jornada.
              </Text>
              <Boton texto="Preparar tarea" onPress={() => alPrepararTarea(destino)} />
            </>
          )}
        </View>
      )}
      {campana && !destino && campana.puedeObservar !== false && (
        <View style={estilos.panel}>
          <Text accessibilityRole="header" style={estilos.subtitulo}>
            Observación
          </Text>
          <Text style={estilos.etiqueta}>Descripción</Text>
          <TextInput
            accessibilityLabel="Descripción"
            multiline
            maxLength={2000}
            style={estilos.campo}
            value={descripcion}
            onChangeText={setDescripcion}
          />
          <View style={estilos.evidencia}>
            <Text style={estilos.etiqueta}>Evidencia de campo</Text>
            <Text style={estilos.detalle}>{foto ? 'Foto lista para guardar' : 'Foto pendiente'}</Text>
            <Boton
              texto={Platform.OS === 'web' ? 'Adjuntar foto' : 'Sacar foto'}
              secundario
              ocupado={ocupado}
              onPress={tomarFoto}
            />
            {foto && (
              <Image
                accessibilityLabel="Vista previa de la foto"
                source={{ uri: foto.uri }}
                style={estilos.fotoVista}
                resizeMode="contain"
              />
            )}
            <Text style={estilos.detalle}>
              {ubicacion ? 'GPS listo para guardar' : 'Ubicación pendiente'}
            </Text>
            <Boton texto="Usar mi ubicación" secundario ocupado={ocupado} onPress={tomarUbicacion} />
            {ubicacion && (
              <Text style={estilos.detalle}>
                Ubicación registrada: {ubicacion.latitud.toFixed(5)}, {ubicacion.longitud.toFixed(5)}
              </Text>
            )}
          </View>
          <Boton texto="Guardar observación" ocupado={ocupado} onPress={guardar} />
        </View>
      )}
      {campana && (
        <View style={estilos.panel}>
          <Text accessibilityRole="header" style={estilos.subtitulo}>
            Jornadas de trabajo
          </Text>
          <Actualizar
            texto="Actualizar tareas"
            estado={estadoTareas}
            ocupado={ocupado}
            onPress={() => alActualizar(campana, tareaAbierta?.id)}
          />
          {!campana.tareas?.length && (
            <Text style={estilos.detalle}>
              No hay tareas disponibles para tu cuenta en esta campaña. Si te asignaron una en Blazor, tocá
              Actualizar tareas con conexión.
            </Text>
          )}
          {!destino &&
            campana.tareas?.map((t) => (
              <Boton
                key={t.id}
                texto={`Registrar jornada: ${t.tipo}`}
                secundario
                ocupado={ocupado || pendientes.some((p) => p.tareaId === t.id)}
                onPress={() => {
                  if (tareaAbierta?.id === t.id) return;

                  setTareaAbierta(t);
                }}
              />
            ))}
          {tareaAbierta && (
            <>
              <Text style={estilos.detalle}>{(tarea ?? tareaAbierta).descripcion}</Text>
              {pendientes.some((p) => p.tareaId === tareaAbierta.id) ? (
                <Text style={estilos.detalle}>
                  Esta tarea tiene una jornada guardada en este dispositivo, pendiente de confirmación.
                </Text>
              ) : (
                <>
                  <Text style={estilos.etiqueta}>Trabajo realizado</Text>
                  <TextInput
                    accessibilityLabel="Trabajo realizado"
                    style={estilos.campo}
                    multiline
                    maxLength={2000}
                    value={trabajo}
                    onChangeText={setTrabajo}
                  />
                  {jornadaBloqueada && (
                    <Text accessibilityLiveRegion="polite" style={estilos.textoError}>
                      {accesoRevocado
                        ? estadoTareas.mensaje
                        : (motivoRetiro ?? 'La tarea dejó de estar disponible para tu cuenta.')}{' '}
                      Se conserva lo que escribiste en este formulario.
                    </Text>
                  )}
                  <Boton
                    texto="Guardar jornada"
                    ocupado={ocupado || estadoTareas?.pendiente || jornadaBloqueada}
                    onPress={guardarJornada}
                  />
                </>
              )}
            </>
          )}
        </View>
      )}
      {!!error && (
        <Text accessibilityRole="alert" style={estilos.error}>
          {error}
        </Text>
      )}
      <Text accessibilityRole="header" style={estilos.subtitulo}>
        Pendientes de sincronización
      </Text>
      <Text accessibilityLiveRegion="polite" style={estilos.estado}>
        {etiquetasEnvio[estadoEnvio]}
      </Text>
      {!!aviso && <Text style={estilos.detalle}>{aviso}</Text>}
      {pendientes.map((p) => (
        <View style={estilos.tarjeta} key={p.datos.operacionId}>
          <Text style={estilos.nombre}>{p.datos.descripcion ?? p.datos.trabajoRealizado}</Text>
          <Text style={estilos.detalle}>
            {p.campana} · {p.revision ? 'Para revisar' : 'Pendiente · guardado en este dispositivo'}
          </Text>
          {p.revision && <Text style={estilos.error}>{p.revision}</Text>}
          {p.tareaId && p.revision && (
            <>
              <Text style={estilos.detalle}>Fecha de la jornada: {p.datos.fecha}</Text>
              <Boton
                texto="Consultar estado de la tarea"
                secundario
                ocupado={ocupado || sincronizando}
                onPress={() => consultarJornada(p)}
              />
              {revision?.operacion === p.datos.operacionId && (
                <View style={estilos.formulario}>
                  {revision.estado === 'Disponible' ? (
                    <>
                      <Text style={estilos.nombre}>Tarea actual: {revision.tipo}</Text>
                      <Text style={estilos.detalle}>
                        {revision.descripcion} · {revision.estadoTarea}
                      </Text>
                      <Text style={estilos.detalle}>{revision.mensaje}</Text>
                      <Boton
                        texto="Confirmar reenvío"
                        ocupado={ocupado || sincronizando}
                        onPress={() => confirmarJornada(p)}
                      />
                    </>
                  ) : (
                    <Text style={estilos.detalle}>La jornada sigue guardada en este dispositivo.</Text>
                  )}
                  <Boton
                    texto="Cerrar revisión"
                    secundario
                    ocupado={ocupado}
                    onPress={() => setRevision(null)}
                  />
                </View>
              )}
            </>
          )}
          {!p.tareaId && (
            <>
              <FotoPendiente base64={p.datos.fotos?.[0]?.base64} estilos={estilos} />
              {p.revision === 'La fecha debe estar entre la apertura de campaña y hoy.' && (
                <Boton
                  texto="Reintentar observación"
                  secundario
                  ocupado={ocupado || sincronizando}
                  onPress={() => reintentarObservacion(p)}
                />
              )}
              {Number.isFinite(p.datos.latitud) && Number.isFinite(p.datos.longitud) && (
                <Text style={estilos.detalle}>
                  {p.datos.latitud.toFixed(5)}, {p.datos.longitud.toFixed(5)}
                </Text>
              )}
            </>
          )}
        </View>
      ))}
      <Boton
        texto="Reintentar ahora"
        secundario
        ocupado={ocupado || sincronizando || !pendientes.some((p) => !p.revision)}
        onPress={() => sincronizar(true)}
      />
    </View>
  );
}
