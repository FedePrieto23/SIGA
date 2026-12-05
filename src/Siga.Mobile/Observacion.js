import { useEffect, useRef, useState } from 'react';
import { Image, Platform, Text, TextInput, View } from 'react-native';
import NetInfo from '@react-native-community/netinfo';
import * as Crypto from 'expo-crypto';
import * as ImagePicker from 'expo-image-picker';
import * as Location from 'expo-location';
import { ImageManipulator, SaveFormat } from 'expo-image-manipulator';
import { pedir } from './api';
import { confirmarPendiente, guardarPendiente, leerPendientes } from './campoLocal';

export default function Observacion({ sesion, campana, visible, alVencer, alActualizar, Boton, estilos }) {
  const [tarea, setTarea] = useState(null);
  const [trabajo, setTrabajo] = useState('');
  const [descripcion, setDescripcion] = useState('');
  const [foto, setFoto] = useState(null);
  const [ubicacion, setUbicacion] = useState(null);
  const [pendientes, setPendientes] = useState([]);
  const [aviso, setAviso] = useState('');
  const [error, setError] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const enviando = useRef(false);
  const reintento = useRef(null);
  const montado = useRef(false);

  function sincronizar() {
    if (enviando.current || !montado.current) return;
    clearTimeout(reintento.current);
    enviando.current = true;
    (async () => {
      const lista = await leerPendientes(sesion.id);
      setPendientes(lista);
      if (!lista.length) return;
      const red = await NetInfo.fetch();
      if (red.isConnected === false) {
        setAviso('Sin conexión. La observación sigue guardada en este dispositivo.');
        return;
      }

      setError('');
      for (const pendiente of lista) {
        if (!montado.current) return;
        const ruta = pendiente.tareaId
          ? `/api/movil/tareas/${pendiente.tareaId}/jornadas`
          : `/api/movil/campanas/${pendiente.campanaId}/observaciones`;
        try {
          await pedir(ruta, { token: sesion.token, datos: pendiente.datos });
        } catch (e) {
          if (![400, 403, 404, 409].includes(e.cause)) throw e;
          const retenido = { ...pendiente, revision: e.message };
          await guardarPendiente(sesion.id, retenido);
          setPendientes(actuales => actuales.map(p =>
            p.datos.operacionId === retenido.datos.operacionId ? retenido : p));
          continue;
        }
        await confirmarPendiente(sesion.id, pendiente.datos.operacionId);
        setPendientes(actuales => actuales.filter(p => p.datos.operacionId !== pendiente.datos.operacionId));
      }
      setAviso('Sincronización revisada. Los registros pendientes siguen en el dispositivo.');
    })().catch(e => {
      if (!montado.current) return;
      if (e.cause === 401) alVencer();
      else if (e.cause === 0) {
        setAviso('No hay conexión con SIGA. El pendiente sigue guardado.');
        reintento.current = setTimeout(sincronizar, 12000);
      }
      else setError(e.message);
    }).finally(() => { enviando.current = false; });
  }

  useEffect(() => {
    montado.current = true;
    sincronizar();
    const cancelar = NetInfo.addEventListener(red => {
      if (red.isConnected) sincronizar();
    });
    return () => {
      montado.current = false;
      cancelar();
      clearTimeout(reintento.current);
    };
  }, [sesion.id, sesion.token]);

  useEffect(() => {
    setDescripcion('');
    setFoto(null);
    setUbicacion(null);
    setTarea(null);
    setTrabajo('');
  }, [campana?.id]);

  async function actuar(accion) {
    if (ocupado) return;
    setOcupado(true);
    setError('');
    setAviso('');
    try { await accion(); }
    catch (e) { setError(e.message); }
    finally { setOcupado(false); }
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
        datos: {
          operacionId: Crypto.randomUUID(),
          tipo: 'Observación',
          descripcion: descripcion.trim(),
          fechaOcurrencia: new Date().toISOString(),
          ...ubicacion,
          fotos: [{
            base64: foto.base64,
            fechaCaptura: foto.fechaCaptura,
            autorCaptura: foto.camara ? sesion.correo : 'No identificado',
            origenDatos: foto.camara ? 'Cámara móvil; GPS indicado durante el registro' : 'Archivo; captura sin metadatos verificados',
            ...(foto.camara ? ubicacion : {}),
          }],
        },
      };
      await guardarPendiente(sesion.id, nuevo);
      setPendientes(actuales => [...actuales, nuevo]);
      setDescripcion('');
      setFoto(null);
      setUbicacion(null);
      setAviso('Observación guardada en el dispositivo.');
      sincronizar();
    });
  }

  function guardarJornada() {
    actuar(async () => {
      if (!campana || !tarea || trabajo.trim().length < 5)
        throw new Error('Describí el trabajo realizado en al menos cinco caracteres.');
      const actuales = await leerPendientes(sesion.id);
      if (actuales.some(p => p.tareaId === tarea.id))
        throw new Error('Esta tarea ya tiene una jornada pendiente. Sincronizala antes de registrar otra.');
      const ahora = new Date();
      const fecha = `${ahora.getFullYear()}-${String(ahora.getMonth() + 1).padStart(2, '0')}-${String(ahora.getDate()).padStart(2, '0')}`;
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
      setPendientes(p => [...p, jornada]);
      setTrabajo('');
      setTarea(null);
      setAviso('Jornada guardada en el dispositivo.');
      sincronizar();
    });
  }

  if (!visible) return null;

  return (
    <View style={estilos.lista}>
      {campana && (
        <View style={estilos.formulario}>
          <Text style={estilos.detalle}>{campana.establecimiento} · {campana.potrero}</Text>
          <Text accessibilityRole="header" style={estilos.subtitulo}>{campana.campana}</Text>
        </View>
      )}
      {campana && campana.puedeObservar !== false && (
        <View style={estilos.formulario}>
          <Text accessibilityRole="header" style={estilos.subtitulo}>Observación</Text>
          <Text style={estilos.etiqueta}>Descripción</Text>
          <TextInput accessibilityLabel="Descripción" multiline maxLength={2000} style={estilos.campo}
            value={descripcion} onChangeText={setDescripcion} />
          <Boton texto={Platform.OS === 'web' ? 'Adjuntar foto' : 'Sacar foto'} secundario ocupado={ocupado} onPress={tomarFoto} />
          {foto && <Image accessibilityLabel="Vista previa de la foto" source={{ uri: foto.uri }} style={{ height: 160, width: '100%' }} resizeMode="contain" />}
          <Boton texto="Usar mi ubicación" secundario ocupado={ocupado} onPress={tomarUbicacion} />
          {ubicacion && <Text style={estilos.detalle}>Ubicación registrada: {ubicacion.latitud.toFixed(5)}, {ubicacion.longitud.toFixed(5)}</Text>}
          <Boton texto="Guardar observación" ocupado={ocupado} onPress={guardar} />
        </View>
      )}
      {campana && (
        <View style={estilos.formulario}>
          <Text accessibilityRole="header" style={estilos.subtitulo}>Jornadas de trabajo</Text>
          <Boton texto="Actualizar tareas" secundario ocupado={ocupado} onPress={() => {
            setTarea(null);
            setTrabajo('');
            alActualizar(campana);
          }} />
          {!(campana.tareas?.length) && <Text style={estilos.detalle}>No hay tareas para registrar jornadas.</Text>}
          {campana.tareas?.map(t => (
            <Boton key={t.id} texto={`Registrar jornada: ${t.tipo}`} secundario
              ocupado={ocupado || pendientes.some(p => p.tareaId === t.id)} onPress={() => {
                setTarea(t);
                setTrabajo('');
              }} />
          ))}
          {tarea && (
            <>
              <Text style={estilos.detalle}>{tarea.descripcion}</Text>
              <Text style={estilos.etiqueta}>Trabajo realizado</Text>
              <TextInput accessibilityLabel="Trabajo realizado" style={estilos.campo} multiline
                maxLength={2000} value={trabajo} onChangeText={setTrabajo} />
              <Boton texto="Guardar jornada" ocupado={ocupado} onPress={guardarJornada} />
            </>
          )}
        </View>
      )}
      {!!error && <Text accessibilityRole="alert" style={estilos.error}>{error}</Text>}
      {!!aviso && <Text accessibilityLiveRegion="polite" style={estilos.detalle}>{aviso}</Text>}
      <Text accessibilityRole="header" style={estilos.subtitulo}>Pendientes de sincronización</Text>
      {pendientes.length === 0 && <Text style={estilos.detalle}>No hay registros pendientes.</Text>}
      {pendientes.map(p => (
        <View style={estilos.tarjeta} key={p.datos.operacionId}>
          <Text style={estilos.nombre}>{p.datos.descripcion ?? p.datos.trabajoRealizado}</Text>
          <Text style={estilos.detalle}>{p.campana} · {p.revision ? 'Para revisar' : 'Pendiente'}</Text>
          {p.revision && <Text style={estilos.error}>{p.revision}</Text>}
          {!p.tareaId && (
            <>
              <Image accessibilityLabel="Foto pendiente" source={{ uri: 'data:image/jpeg;base64,' + p.datos.fotos[0].base64 }}
                style={{ height: 72, width: 100 }} resizeMode="contain" />
              <Text style={estilos.detalle}>{p.datos.latitud.toFixed(5)}, {p.datos.longitud.toFixed(5)}</Text>
            </>
          )}
        </View>
      ))}
      <Boton texto="Sincronizar ahora" secundario ocupado={ocupado} onPress={sincronizar} />
    </View>
  );
}
