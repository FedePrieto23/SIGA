import { useEffect, useRef, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import { SafeAreaProvider, SafeAreaView } from 'react-native-safe-area-context';
import { pedir, falloTemporal } from './api';
import { guardarSesion, leerSesion } from './sesion';
import { guardarPreparada, leerPreparada, leerCampanaGuardada } from './campoLocal';
import Observacion from './Observacion';
import AvisosTareas from './AvisosTareas';
import MisTareas, { useTareasAsignadas } from './MisTareas';
import ChatSiga from './ChatSiga';

function Boton({ texto, onPress, ocupado, secundario, ligero, accesibilidad }) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={accesibilidad}
      disabled={ocupado}
      onPress={onPress}
      style={[
        estilos.boton,
        secundario && estilos.secundario,
        ligero && estilos.ligero,
        ocupado && estilos.desactivado,
      ]}
    >
      <Text style={secundario || ligero ? estilos.textoSecundario : estilos.textoBoton}>{texto}</Text>
    </Pressable>
  );
}

function Actualizar({ texto, estado, ocupado, onPress }) {
  return (
    <View>
      <Boton texto={texto} ligero ocupado={ocupado || estado?.pendiente} onPress={onPress} />
      <View style={estilos.actualizacion}>
        {estado?.pendiente && <ActivityIndicator size="small" color="#244437" />}
        <Text
          accessibilityLiveRegion="polite"
          numberOfLines={2}
          style={[estilos.detalle, estado?.fallo && estilos.textoError]}
        >
          {estado?.pendiente ? 'Actualizando…' : (estado?.mensaje ?? '')}
        </Text>
      </View>
    </View>
  );
}

function ResumenCampo({ tareas, resumen, alAbrir }) {
  const total = tareas.tareas?.length ?? '—';

  return (
    <View style={estilos.resumen}>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={'Tareas: ' + total}
        onPress={alAbrir}
        style={[estilos.indicador, estilos.indicadorAccion]}
      >
        <Text style={estilos.indicadorNumero}>{total}</Text>
        <Text style={estilos.indicadorNombre}>Tareas</Text>
        <Text style={estilos.indicadorDetalle}>
          {tareas.desactualizada ? 'Última lista' : 'Ver mis tareas ›'}
        </Text>
      </Pressable>
      {[
        ['Pendientes', resumen.pendientes ?? '—', 'Dispositivo'],
        ['Enviados', resumen.enviados, 'Esta sesión'],
      ].map(([nombre, valor, detalle]) => (
        <View key={nombre} style={estilos.indicador}>
          <Text style={estilos.indicadorNumero}>{valor}</Text>
          <Text style={estilos.indicadorNombre}>{nombre}</Text>
          <Text style={estilos.indicadorDetalle}>{detalle}</Text>
        </View>
      ))}
    </View>
  );
}

function Directorio() {
  const [correo, setCorreo] = useState('');
  const [clave, setClave] = useState('');
  const [sesion, setSesion] = useState(null);
  const [iniciando, setIniciando] = useState(true);
  const [preparada, setPreparada] = useState(null);
  const [resumen, setResumen] = useState({ pendientes: null, enviados: 0 });
  const [enCampo, setEnCampo] = useState(false);
  const [misTareas, setMisTareas] = useState(false);
  const [destino, setDestino] = useState(null);
  const [detalleSinCampana, setDetalleSinCampana] = useState(false);
  const [detalleOffline, setDetalleOffline] = useState(false);
  const tareasAsignadas = useTareasAsignadas(sesion);
  const [potrero, setPotrero] = useState(null);
  const [campanas, setCampanas] = useState([]);
  const token = sesion?.token;
  const [empresas, setEmpresas] = useState([]);
  const [establecimientos, setEstablecimientos] = useState([]);
  const [empresa, setEmpresa] = useState(null);
  const [ficha, setFicha] = useState(null);
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState('');
  const [actualizacion, setActualizacion] = useState(null);
  const peticionActualizacion = useRef(null);

  useEffect(() => {
    async function restaurar() {
      try {
        const anterior = await leerSesion();

        if (!anterior) return;

        const guardada = await leerPreparada(anterior.id);
        setPreparada(guardada);
        setEnCampo(!!guardada);
        setSesion(anterior);

        try {
          setEmpresas(await pedir('/api/empresas', { token: anterior.token }));
        } catch (e) {
          if (e.cause === 401) await salir(true);
        }
      } catch {
        setError('No se pudo recuperar la sesión. Ingresá de nuevo.');
      } finally {
        setIniciando(false);
      }
    }

    restaurar();
  }, []);

  async function salir(vencida = false) {
    try {
      await guardarSesion(null);
    } catch {
      setError('No se pudo borrar la sesión de este dispositivo. Volvé a intentar.');
      return;
    }

    peticionActualizacion.current = null;
    setActualizacion(null);
    setSesion(null);
    setPotrero(null);
    setCampanas([]);
    setPreparada(null);
    setResumen({ pendientes: null, enviados: 0 });
    setEnCampo(false);
    setMisTareas(false);
    setDestino(null);
    setDetalleSinCampana(false);
    setDetalleOffline(false);
    setEmpresas([]);
    setEmpresa(null);
    setEstablecimientos([]);
    setFicha(null);
    setClave('');
    setError(vencida ? 'La sesión venció. Volvé a ingresar para sincronizar.' : '');
  }

  async function cargar(accion) {
    if (ocupado) return;

    setOcupado(true);
    setError('');

    try {
      await accion();
    } catch (e) {
      if (token && e.cause === 401) await salir(true);

      setError(e.message);
    } finally {
      setOcupado(false);
    }
  }

  function ingresar() {
    if (!correo.trim() || !clave) {
      setError('Ingresá tu correo y contraseña.');
      return;
    }

    cargar(async () => {
      const acceso = await pedir('/api/movil/sesion', { datos: { email: correo.trim(), password: clave } });
      const cuenta = await pedir('/api/movil/cuenta', { token: acceso.accessToken });
      const lista = await pedir('/api/empresas', { token: acceso.accessToken });
      const guardada = await leerPreparada(cuenta.id);
      const nueva = { ...cuenta, token: acceso.accessToken };
      await guardarSesion(nueva);
      setPreparada(guardada);
      setEmpresas(lista);
      setSesion(nueva);
      setClave('');
    });
  }

  function abrirEmpresa(e) {
    cargar(async () => {
      setEstablecimientos(await pedir(`/api/empresas/${e.id}/establecimientos`, { token }));
      setEmpresa(e);
    });
  }

  function abrirCampo(campo) {
    cargar(async () => {
      setFicha(await pedir(`/api/establecimientos/${campo.id}/ficha`, { token }));
    });
  }

  function abrirPotrero(p) {
    cargar(async () => {
      setCampanas(await pedir(`/api/potreros/${p.id}/campanas`, { token }));
      setPotrero(p);
    });
  }

  function preparar(campana) {
    cargar(async () => {
      peticionActualizacion.current = null;
      setActualizacion(null);
      const datos = await pedir(`/api/movil/campanas/${campana.id}/captura`, { token });
      await guardarPreparada(sesion.id, datos);
      setPreparada(datos);
      setDestino(null);
      setDetalleSinCampana(false);
      setDetalleOffline(false);
      setEnCampo(true);
    });
  }

  function abrirMisTareas() {
    setError('');
    setMisTareas(true);
    tareasAsignadas.actualizar();
  }

  function verTarea(tarea) {
    cargar(async () => {
      peticionActualizacion.current = null;
      setActualizacion(null);
      let datos;
      let offline = false;

      try {
        datos = await pedir(
          '/api/movil/campanas/' + tarea.campanaId + '/captura?tareaAbiertaId=' + tarea.id,
          { token },
        );
      } catch (e) {
        if (!falloTemporal(e.cause)) {
          tareasAsignadas.actualizar();
          throw e;
        }

        offline = true;
        datos = await leerCampanaGuardada(sesion.id, tarea.campanaId);
      }

      if (datos && !datos.tareas.some((t) => t.id === tarea.id)) {
        if (offline) datos = null;
        else {
          tareasAsignadas.actualizar();
          throw new Error('La tarea ya no está disponible para tu cuenta. Actualizá Mis tareas.');
        }
      }

      if (datos) {
        await guardarPreparada(sesion.id, datos);
        setPreparada(datos);
      }

      setActualizacion(null);
      setDestino(tarea);
      setDetalleSinCampana(!datos);
      setDetalleOffline(offline);
      setMisTareas(true);
      setEnCampo(true);
      setEmpresa(null);
      setFicha(null);
      setPotrero(null);
    });
  }

  async function actualizar(zona, ruta, aplicar, mensaje) {
    if (ocupado || peticionActualizacion.current) return;

    const peticion = {};
    peticionActualizacion.current = peticion;
    setActualizacion({ zona, pendiente: true });

    try {
      const datos = await pedir(ruta, { token });

      if (peticionActualizacion.current !== peticion) return;

      await aplicar(datos);

      if (peticionActualizacion.current === peticion) setActualizacion({ zona, mensaje });
    } catch (e) {
      if (peticionActualizacion.current !== peticion) return;
      if (e.cause === 401) await salir(true);
      else setActualizacion({ zona, mensaje: e.message, fallo: true, codigo: e.cause });
    } finally {
      if (peticionActualizacion.current === peticion) peticionActualizacion.current = null;
    }
  }

  const estadoDe = (zona) => (actualizacion?.zona === zona ? actualizacion : null);

  function actualizarTareas(campana, tareaAbiertaId) {
    const consulta = tareaAbiertaId ? `?tareaAbiertaId=${tareaAbiertaId}` : '';
    actualizar(
      `tareas-${campana.id}`,
      `/api/movil/campanas/${campana.id}/captura${consulta}`,
      async (datos) => {
        await guardarPreparada(sesion.id, datos);
        setPreparada((actual) => (actual?.id === campana.id ? datos : actual));
        setDetalleOffline(false);
      },
      'Tareas actualizadas.',
    );
  }

  function volver() {
    setError('');

    if (enCampo) {
      setEnCampo(false);
      setDestino(null);
      setDetalleSinCampana(false);
      setDetalleOffline(false);
    } else if (misTareas) setMisTareas(false);
    else if (potrero) setPotrero(null);
    else if (ficha) setFicha(null);
    else setEmpresa(null);
  }

  return (
    <SafeAreaView style={estilos.pantalla}>
      <ScrollView contentContainerStyle={estilos.contenido} keyboardShouldPersistTaps="handled">
        <View style={estilos.cabecera}>
          <View style={estilos.identidad}>
            <Text style={estilos.marca}>
              SIGA<Text style={estilos.punto}>.</Text>
            </Text>
            <Text style={estilos.lema}>CUADERNO DE CAMPO</Text>
          </View>
          {token && <Boton texto="Salir" secundario ocupado={ocupado} onPress={() => salir()} />}
        </View>
        {(empresa || enCampo || misTareas) && (
          <Boton
            texto={
              enCampo
                ? destino
                  ? '‹ Volver a mis tareas'
                  : '‹ Volver al directorio'
                : misTareas
                  ? '‹ Volver a Inicio'
                  : potrero
                    ? '‹ Potreros'
                    : ficha
                      ? '‹ Establecimientos'
                      : '‹ Tus empresas'
            }
            ligero
            ocupado={ocupado}
            onPress={volver}
          />
        )}
        <Text accessibilityRole="header" style={estilos.titulo}>
          {enCampo
            ? destino
              ? 'Detalle de tarea'
              : 'Trabajo de campo'
            : misTareas
              ? 'Mis tareas'
              : (potrero?.nombre ??
                ficha?.establecimiento.nombre ??
                empresa?.nombre ??
                (token ? 'Tus empresas' : 'Ingresar a SIGA'))}
        </Text>
        {token && !enCampo && !misTareas && !empresa && (
          <Text style={estilos.detalle}>Inicio · Tu actividad en el campo</Text>
        )}
        {!!error && (
          <Text accessibilityRole="alert" style={estilos.error}>
            {error}
          </Text>
        )}
        {(ocupado || iniciando) && <ActivityIndicator accessibilityLabel="Cargando" color="#244437" />}
        {token && !enCampo && !misTareas && !empresa && (
          <ResumenCampo tareas={tareasAsignadas} resumen={resumen} alAbrir={abrirMisTareas} />
        )}
        {token && !enCampo && misTareas && (
          <MisTareas
            datos={tareasAsignadas}
            alVer={verTarea}
            Boton={Boton}
            estilos={estilos}
            ocupado={ocupado}
          />
        )}
        {sesion && !misTareas && (
          <AvisosTareas
            key={`avisos-${sesion.id}`}
            sesion={sesion}
            tareas={tareasAsignadas.tareas}
            desactualizada={tareasAsignadas.desactualizada}
            alVer={verTarea}
            Boton={Boton}
            estilos={estilos}
            ocupado={ocupado}
          />
        )}
        {sesion && (
          <Observacion
            key={sesion.id}
            sesion={sesion}
            campana={detalleSinCampana ? null : preparada}
            destino={destino}
            detalleOffline={detalleOffline}
            alPrepararTarea={verTarea}
            visible={enCampo}
            alVencer={() => salir(true)}
            alActualizar={actualizarTareas}
            alResumen={setResumen}
            Actualizar={Actualizar}
            estadoTareas={estadoDe(`tareas-${preparada?.id}`)}
            Boton={Boton}
            estilos={estilos}
          />
        )}
        {token && !enCampo && !misTareas && (
          <View style={estilos.campanaCard}>
            <Text style={estilos.antetitulo}>{preparada ? 'CAMPAÑA PREPARADA' : 'TRABAJO DE CAMPO'}</Text>
            <Text style={estilos.subtitulo}>{preparada?.campana ?? 'Prepará tu próxima salida'}</Text>
            <Text style={estilos.detalle}>
              {preparada
                ? `${preparada.establecimiento} · ${preparada.potrero}`
                : 'Elegí una empresa y un potrero para preparar una campaña.'}
            </Text>
            <Boton
              texto={preparada ? 'Continuar en campo' : 'Pendientes de campo'}
              secundario={!preparada}
              ocupado={ocupado}
              onPress={() => setEnCampo(true)}
            />
          </View>
        )}
        {iniciando || enCampo || misTareas ? null : !token ? (
          <View style={estilos.formulario}>
            <Text style={estilos.etiqueta}>Correo electrónico</Text>
            <TextInput
              accessibilityLabel="Correo electrónico"
              style={estilos.campo}
              value={correo}
              onChangeText={setCorreo}
              keyboardType="email-address"
              autoComplete="email"
              autoCapitalize="none"
              autoCorrect={false}
            />
            <Text style={estilos.etiqueta}>Contraseña</Text>
            <TextInput
              accessibilityLabel="Contraseña"
              style={estilos.campo}
              value={clave}
              onChangeText={setClave}
              secureTextEntry
              autoComplete="current-password"
              onSubmitEditing={ingresar}
            />
            <Boton texto="Ingresar" ocupado={ocupado} onPress={ingresar} />
          </View>
        ) : potrero ? (
          <View style={estilos.lista}>
            <Text accessibilityRole="header" style={estilos.subtitulo}>
              Campañas abiertas
            </Text>
            <Actualizar
              texto="Actualizar campañas"
              estado={estadoDe(`campanas-${potrero.id}`)}
              ocupado={ocupado}
              onPress={() =>
                actualizar(
                  `campanas-${potrero.id}`,
                  `/api/potreros/${potrero.id}/campanas`,
                  setCampanas,
                  'Campañas actualizadas.',
                )
              }
            />
            {!campanas.some((c) => !c.fechaCierre) && (
              <Text style={estilos.detalle}>
                Este potrero no tiene campañas abiertas. Si abrieron una en Blazor, actualizá con conexión.
              </Text>
            )}
            {campanas
              .filter((c) => !c.fechaCierre)
              .map((c) => (
                <Boton
                  key={c.id}
                  texto={`Preparar ${c.nombre}`}
                  secundario
                  ocupado={ocupado}
                  onPress={() => preparar(c)}
                />
              ))}
          </View>
        ) : ficha ? (
          <View style={estilos.lista}>
            <Text style={estilos.detalle}>{ficha.establecimiento.ubicacion}</Text>
            <Text accessibilityRole="header" style={estilos.subtitulo}>
              Potreros
            </Text>
            <Actualizar
              texto="Actualizar potreros"
              estado={estadoDe(`potreros-${ficha.establecimiento.id}`)}
              ocupado={ocupado}
              onPress={() => {
                const id = ficha.establecimiento.id;
                actualizar(
                  `potreros-${id}`,
                  `/api/establecimientos/${id}/ficha`,
                  (datos) => setFicha((actual) => (actual?.establecimiento.id === id ? datos : actual)),
                  'Potreros actualizados.',
                );
              }}
            />
            {!ficha.potreros.length && (
              <Text style={estilos.detalle}>Todavía no hay potreros registrados.</Text>
            )}
            {ficha.potreros.map((p) => (
              <View key={p.id} style={estilos.tarjeta}>
                <Text style={estilos.nombre}>{p.nombre}</Text>
                <Text style={estilos.detalle}>
                  {p.superficieHectareas.toLocaleString('es-UY')} ha · {p.activo ? 'Activo' : 'Inactivo'}
                </Text>
                <Text style={estilos.detalle}>{p.referenciaLimites}</Text>
                {p.activo && (
                  <Boton
                    texto={`Campañas de ${p.nombre}`}
                    secundario
                    ocupado={ocupado}
                    onPress={() => abrirPotrero(p)}
                  />
                )}
              </View>
            ))}
          </View>
        ) : (
          <View style={estilos.lista}>
            {!empresa && (
              <Actualizar
                texto="Actualizar empresas"
                estado={estadoDe('empresas')}
                ocupado={ocupado}
                onPress={() => actualizar('empresas', '/api/empresas', setEmpresas, 'Empresas actualizadas.')}
              />
            )}
            {empresa && (
              <Text accessibilityRole="header" style={estilos.subtitulo}>
                Establecimientos
              </Text>
            )}
            {(empresa ? establecimientos : empresas).length === 0 && (
              <Text style={estilos.detalle}>
                {empresa ? 'No hay establecimientos disponibles.' : 'No tenés empresas asignadas.'}
              </Text>
            )}
            {(empresa ? establecimientos : empresas).map((item) => (
              <Boton
                key={item.id}
                texto={item.nombre}
                secundario
                ocupado={ocupado}
                onPress={() => (empresa ? abrirCampo(item) : abrirEmpresa(item))}
              />
            ))}
          </View>
        )}
      </ScrollView>
      {sesion && (
        <ChatSiga
          key={`chat-${sesion.id}`}
          sesion={sesion}
          potreroId={!enCampo ? potrero?.id : null}
          campanaId={enCampo ? (destino?.campanaId ?? preparada?.id) : null}
          Boton={Boton}
          estilos={estilos}
        />
      )}
    </SafeAreaView>
  );
}

export default function App() {
  return (
    <SafeAreaProvider>
      <Directorio />
    </SafeAreaProvider>
  );
}

const estilos = StyleSheet.create({
  pantalla: { flex: 1, backgroundColor: '#f3f1e6' },
  contenido: { padding: 18, gap: 14, width: '100%', maxWidth: 520, alignSelf: 'center' },
  cabecera: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    backgroundColor: '#244437',
    borderRadius: 16,
    padding: 16,
    gap: 8,
  },
  identidad: { flex: 1 },
  lema: { color: '#e2e7ce', fontSize: 10, fontWeight: '700', letterSpacing: 1.3 },
  marca: { color: '#fffdf3', fontSize: 34, fontWeight: '900' },
  punto: { color: '#f0ab7f' },
  titulo: { color: '#233f31', fontSize: 29, fontWeight: '700' },
  subtitulo: { color: '#233f31', fontSize: 21, fontWeight: '700' },
  lista: { gap: 12 },
  formulario: { gap: 10 },
  resumen: { flexDirection: 'row', gap: 7 },
  indicador: {
    flex: 1,
    backgroundColor: '#fffdf5',
    borderColor: '#d3d6c3',
    borderWidth: 1,
    borderRadius: 12,
    padding: 10,
    gap: 3,
  },
  indicadorAccion: { backgroundColor: '#e3e9d9', borderColor: '#657f56' },
  indicadorNumero: { color: '#244437', fontSize: 25, fontWeight: '800' },
  indicadorNombre: { color: '#244437', fontSize: 13, fontWeight: '700' },
  indicadorDetalle: { color: '#465044', fontSize: 11 },
  campanaCard: {
    backgroundColor: '#e3e9d9',
    borderColor: '#c3cdb7',
    borderWidth: 1,
    borderRadius: 16,
    padding: 15,
    gap: 10,
  },
  antetitulo: { color: '#3b5a42', fontWeight: '800', fontSize: 11, letterSpacing: 1 },
  panel: {
    backgroundColor: '#fffdf5',
    borderColor: '#d3d6c3',
    borderWidth: 1,
    borderRadius: 16,
    padding: 14,
    gap: 10,
  },
  evidencia: { backgroundColor: '#edf0e3', borderRadius: 12, padding: 10, gap: 8 },
  fotoVista: { height: 136, width: '100%', borderRadius: 8 },
  ligero: { backgroundColor: 'transparent', borderWidth: 0, alignSelf: 'flex-start', paddingHorizontal: 4 },
  etiqueta: { color: '#26392d', fontSize: 16, fontWeight: '600' },
  campo: {
    backgroundColor: '#fbfaf4',
    minHeight: 48,
    borderWidth: 1,
    borderColor: '#978f78',
    borderRadius: 6,
    padding: 12,
    color: '#24382d',
    fontSize: 16,
  },
  boton: {
    backgroundColor: '#244437',
    borderRadius: 10,
    minHeight: 48,
    padding: 12,
    justifyContent: 'center',
  },
  secundario: { backgroundColor: '#fbfaf4', borderWidth: 1, borderColor: '#9b9f86' },
  desactivado: { opacity: 0.55 },
  textoBoton: { color: '#fff', fontWeight: '700', fontSize: 16, textAlign: 'center' },
  textoSecundario: { color: '#233f31', fontWeight: '600', fontSize: 16 },
  tarjeta: {
    backgroundColor: '#fbfaf4',
    borderRadius: 12,
    borderLeftWidth: 4,
    borderLeftColor: '#657f56',
    padding: 14,
    gap: 4,
  },
  nombre: { color: '#233f31', fontSize: 18, fontWeight: '700' },
  detalle: { color: '#465044', fontSize: 15 },
  actualizacion: { height: 40, flexDirection: 'row', alignItems: 'center', gap: 8 },
  estado: { color: '#233f31', fontSize: 16, fontWeight: '700' },
  textoError: { color: '#7e2b1b' },
  error: { color: '#7e2b1b', backgroundColor: '#f5dfd4', padding: 12, borderRadius: 6 },
});
