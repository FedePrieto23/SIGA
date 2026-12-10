import { useEffect, useRef, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import { SafeAreaProvider, SafeAreaView } from 'react-native-safe-area-context';
import { pedir } from './api';
import { guardarSesion, leerSesion } from './sesion';
import { guardarPreparada, leerPreparada } from './campoLocal';
import Observacion from './Observacion';
import AvisosTareas from './AvisosTareas';
import ChatSiga from './ChatSiga';

function Boton({ texto, onPress, ocupado, secundario }) {
  return (
    <Pressable
      accessibilityRole="button"
      disabled={ocupado}
      onPress={onPress}
      style={[estilos.boton, secundario && estilos.secundario, ocupado && estilos.desactivado]}
    >
      <Text style={secundario ? estilos.textoSecundario : estilos.textoBoton}>{texto}</Text>
    </Pressable>
  );
}

function Actualizar({ texto, estado, ocupado, onPress }) {
  return (
    <View>
      <Boton texto={texto} secundario ocupado={ocupado || estado?.pendiente} onPress={onPress} />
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

function Directorio() {
  const [correo, setCorreo] = useState('');
  const [clave, setClave] = useState('');
  const [sesion, setSesion] = useState(null);
  const [iniciando, setIniciando] = useState(true);
  const [preparada, setPreparada] = useState(null);
  const [enCampo, setEnCampo] = useState(false);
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
    setEnCampo(false);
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
      const datos = await pedir(`/api/movil/campanas/${campana.id}/captura`, { token });
      await guardarPreparada(sesion.id, datos);
      setPreparada(datos);
      setEnCampo(true);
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
      },
      'Tareas actualizadas.',
    );
  }

  function volver() {
    setError('');
    if (enCampo) setEnCampo(false);
    else if (potrero) setPotrero(null);
    else if (ficha) setFicha(null);
    else setEmpresa(null);
  }

  return (
    <SafeAreaView style={estilos.pantalla}>
      <ScrollView contentContainerStyle={[estilos.contenido, sesion && { paddingBottom: 90 }]} keyboardShouldPersistTaps="handled">
        <View style={estilos.cabecera}>
          <Text style={estilos.marca}>
            SIGA<Text style={estilos.punto}>.</Text>
          </Text>
          {token && <Boton texto="Salir" secundario ocupado={ocupado} onPress={() => salir()} />}
        </View>
        {(empresa || enCampo) && (
          <Boton
            texto={
              enCampo
                ? '‹ Volver al directorio'
                : potrero
                  ? '‹ Potreros'
                  : ficha
                    ? '‹ Establecimientos'
                    : '‹ Tus empresas'
            }
            secundario
            ocupado={ocupado}
            onPress={volver}
          />
        )}
        <Text accessibilityRole="header" style={estilos.titulo}>
          {enCampo
            ? 'Trabajo de campo'
            : (potrero?.nombre ??
              ficha?.establecimiento.nombre ??
              empresa?.nombre ??
              (token ? 'Tus empresas' : 'Ingresar a SIGA'))}
        </Text>
        {!!error && (
          <Text accessibilityRole="alert" style={estilos.error}>
            {error}
          </Text>
        )}
        {(ocupado || iniciando) && <ActivityIndicator accessibilityLabel="Cargando" color="#244437" />}
        {sesion && <AvisosTareas key={`avisos-${sesion.id}`} sesion={sesion} Boton={Boton} estilos={estilos} />}
        {sesion && (
          <Observacion
            key={sesion.id}
            sesion={sesion}
            campana={preparada}
            visible={enCampo}
            alVencer={() => salir(true)}
            alActualizar={actualizarTareas}
            Actualizar={Actualizar}
            estadoTareas={estadoDe(`tareas-${preparada?.id}`)}
            Boton={Boton}
            estilos={estilos}
          />
        )}
        {token && !enCampo && (
          <Boton
            texto={preparada ? 'Continuar en campo' : 'Pendientes de campo'}
            secundario
            ocupado={ocupado}
            onPress={() => setEnCampo(true)}
          />
        )}
        {iniciando || enCampo ? null : !token ? (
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
        <ChatSiga key={`chat-${sesion.id}`} sesion={sesion} potreroId={!enCampo ? potrero?.id : null}
          campanaId={enCampo ? preparada?.id : null} Boton={Boton} estilos={estilos} />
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
  pantalla: { flex: 1, backgroundColor: '#efeddf' },
  contenido: { padding: 24, gap: 16, width: '100%', maxWidth: 520, alignSelf: 'center' },
  cabecera: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  marca: { color: '#233f31', fontSize: 38, fontWeight: '900' },
  punto: { color: '#a33e27' },
  titulo: { color: '#233f31', fontSize: 32, fontWeight: '700' },
  subtitulo: { color: '#233f31', fontSize: 21, fontWeight: '700' },
  lista: { gap: 12 },
  formulario: { gap: 10 },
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
    backgroundColor: '#a33e27',
    borderRadius: 6,
    minHeight: 46,
    padding: 12,
    justifyContent: 'center',
  },
  secundario: { backgroundColor: '#fbfaf4', borderWidth: 1, borderColor: '#9b9f86' },
  desactivado: { opacity: 0.55 },
  textoBoton: { color: '#fff', fontWeight: '700', fontSize: 16, textAlign: 'center' },
  textoSecundario: { color: '#233f31', fontWeight: '600', fontSize: 16 },
  tarjeta: {
    backgroundColor: '#fbfaf4',
    borderRadius: 6,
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
