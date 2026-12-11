import { useEffect, useRef, useState } from 'react';
import {
  Image,
  Keyboard,
  KeyboardAvoidingView,
  Modal,
  Platform,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
  useWindowDimensions,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { pedir } from './api';
import { leerPendientes } from './campoLocal';
import { buscarPendientes, fechaUruguay } from './chatBusqueda';

export default function ChatSiga({ sesion, potreroId, campanaId, Boton, estilos }) {
  const [abierto, setAbierto] = useState(false);
  const [teclado, setTeclado] = useState(false);
  const [escribiendo, setEscribiendo] = useState(false);
  const { height } = useWindowDimensions();
  const compacto = escribiendo || height < 560;
  const [pregunta, setPregunta] = useState('');
  const [mensajes, setMensajes] = useState([]);
  const [potreros, setPotreros] = useState([]);
  const [seleccion, setSeleccion] = useState(null);
  const [elegir, setElegir] = useState(false);
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState('');
  const [geminiDisponible, setGeminiDisponible] = useState(false);
  const [demoIA, setDemoIA] = useState(false);
  const [fotos, setFotos] = useState({});
  const [detalles, setDetalles] = useState({});
  const [detalleFuentes, setDetalleFuentes] = useState({});
  const [cargandoContexto, setCargandoContexto] = useState(false);
  const scroll = useRef(null);
  const enviando = useRef(false);

  useEffect(() => {
    if (Platform.OS === 'web') {
      const enfocado = () => setTeclado(['INPUT', 'TEXTAREA'].includes(document.activeElement?.tagName));
      const alSalir = () => requestAnimationFrame(enfocado);
      document.addEventListener('focusin', enfocado);
      document.addEventListener('focusout', alSalir);
      return () => {
        document.removeEventListener('focusin', enfocado);
        document.removeEventListener('focusout', alSalir);
      };
    }

    const mostrar = Keyboard.addListener('keyboardDidShow', () => setTeclado(true));
    const ocultar = Keyboard.addListener('keyboardDidHide', () => setTeclado(false));

    return () => {
      mostrar.remove();
      ocultar.remove();
    };
  }, []);

  function cerrar() {
    Keyboard.dismiss();
    setEscribiendo(false);
    setAbierto(false);
  }

  async function abrir() {
    setAbierto(true);
    setError('');
    setCargandoContexto(true);

    try {
      setPotreros(await pedir('/api/chat/potreros', { token: sesion.token }));
      const estado = await pedir('/api/chat/estado', { token: sesion.token });
      setGeminiDisponible(estado.disponible);
      if (!estado.disponible) setDemoIA(false);
    } catch (e) {
      setError(e.message);
    } finally {
      setCargandoContexto(false);
    }
  }

  async function abrirFuente(fuente) {
    if (enviando.current) return;

    enviando.current = true;
    setOcupado(true);
    setError('');

    try {
      const ruta = fuente.tareaId
        ? '/api/chat/tareas/' + fuente.campanaId + '/' + fuente.tareaId
        : '/api/chat/campanas/' + fuente.campanaId;
      const detalle = await pedir(ruta, { token: sesion.token });
      setDetalleFuentes((anteriores) => ({ ...anteriores, [fuente.ruta]: detalle }));
    } catch (e) {
      setError(e.message);
    } finally {
      enviando.current = false;
      setOcupado(false);
    }
  }

  async function abrirRegistro(fuente) {
    if (enviando.current) return;

    enviando.current = true;
    setOcupado(true);
    setError('');

    try {
      const detalle = await pedir(
        '/api/chat/observaciones/' + fuente.campanaId + '/' + fuente.observacionId,
        {
          token: sesion.token,
        },
      );
      setDetalles((anteriores) => ({ ...anteriores, [fuente.observacionId]: detalle }));
    } catch (e) {
      setError(e.message);
    } finally {
      enviando.current = false;
      setOcupado(false);
    }
  }

  async function analizarFoto(id) {
    if (enviando.current) return;

    enviando.current = true;
    setOcupado(true);
    setError('');

    try {
      const resultado = await pedir('/api/chat/fotos/' + id + '/analizar', {
        token: sesion.token,
        datos: {},
      });
      setFotos((anteriores) => ({ ...anteriores, [id]: resultado }));
    } catch (e) {
      setError(e.message);
    } finally {
      enviando.current = false;
      setOcupado(false);
    }
  }

  async function consultar(texto) {
    if (enviando.current || cargandoContexto || !texto.trim()) return;

    enviando.current = true;
    setOcupado(true);
    setError('');
    let pendientes = [];

    try {
      const id = seleccion?.id ?? potreroId;
      const lista = await leerPendientes(sesion.id);
      pendientes = buscarPendientes(
        lista
          .filter((p) => !p.tareaId)
          .map((p) => ({
            id: p.datos.operacionId,
            descripcion: p.datos.descripcion,
            campana: p.campana,
            campanaId: p.campanaId,
            potrero: p.potrero,
            potreroId: p.potreroId,
            registrada: fechaUruguay(p.datos.fechaOcurrencia),
          })),
        texto,
        id,
        campanaId,
        !!seleccion,
      );
      const respuesta = await pedir('/api/chat/consulta', {
        token: sesion.token,
        datos: {
          pregunta: texto.trim(),
          potreroId: id ?? null,
          campanaId: id ? null : (campanaId ?? null),
          limitarPotrero: !!seleccion,
          demoIA: demoIA && geminiDisponible,
          pendientes: pendientes.map((p) => p.id),
        },
      });
      setMensajes((anteriores) => [...anteriores, { pregunta: texto, respuesta, pendientes }].slice(-30));
      setPregunta('');
    } catch (e) {
      if (pendientes.length && (e.cause === 0 || e.cause >= 500)) {
        const respuesta = { texto: 'No pude consultar SIGA. No puedo confirmar el envío.', fuentes: [] };
        setMensajes((anteriores) => [...anteriores, { pregunta: texto, respuesta, pendientes }].slice(-30));
        setPregunta('');
      } else setError(e.message);
    } finally {
      enviando.current = false;
      setOcupado(false);
    }
  }

  return (
    <>
      {!abierto && (!teclado || Platform.OS === 'web') && (
        <View style={chat.barra}>
          {teclado ? (
            <View style={chat.espacioBoton} />
          ) : (
            <Pressable accessibilityRole="button" style={chat.boton} onPress={abrir}>
              <Text style={chat.botonTexto}>{'◌  Chat SIGA'}</Text>
            </Pressable>
          )}
        </View>
      )}
      <Modal visible={abierto} animationType="slide" onRequestClose={cerrar}>
        <SafeAreaView style={chat.pantalla}>
          <KeyboardAvoidingView style={chat.cuerpo} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
            <View style={chat.cabecera}>
              <View>
                <Text style={estilos.subtitulo}>Chat SIGA</Text>
                <Text style={estilos.detalle}>Ayuda y consultas de tus registros</Text>
              </View>
              <Boton texto="Cerrar chat" secundario onPress={cerrar} />
            </View>
            {!compacto && (
              <View style={chat.contexto}>
                <Text style={estilos.detalle}>Potrero de referencia (opcional)</Text>
                <Boton
                  texto={seleccion?.nombre ?? 'Usar potrero actual / elegir'}
                  secundario
                  onPress={() => setElegir(!elegir)}
                />
                {elegir && (
                  <ScrollView style={chat.selector}>
                    <Boton
                      texto="Usar el potrero actual"
                      secundario
                      onPress={() => {
                        setSeleccion(null);
                        setElegir(false);
                      }}
                    />
                    {potreros.map((p) => (
                      <Boton
                        key={p.id}
                        texto={p.nombre + ' · ' + p.establecimiento + ' · ' + p.empresa}
                        secundario
                        onPress={() => {
                          setSeleccion(p);
                          setElegir(false);
                        }}
                      />
                    ))}
                  </ScrollView>
                )}
                {cargandoContexto ? (
                  <Text accessibilityLiveRegion="polite" style={estilos.detalle}>
                    Cargando el contexto de SIGA…
                  </Text>
                ) : geminiDisponible ? (
                  <>
                    <Boton
                      texto={demoIA ? 'Gemini demo: activado' : 'Consulta ficticia · usar Gemini'}
                      secundario
                      ocupado={ocupado}
                      onPress={() => setDemoIA(!demoIA)}
                    />
                    <Text style={estilos.detalle}>
                      Demo ficticia: consultas de horario, ayuda y resúmenes. No ingreses datos reales.
                    </Text>
                  </>
                ) : (
                  <Text style={estilos.detalle}>
                    Gemini desactivado · búsqueda por reglas. Análisis de fotos no disponible.
                  </Text>
                )}
              </View>
            )}
            <ScrollView
              ref={scroll}
              style={chat.mensajes}
              contentContainerStyle={chat.contenido}
              keyboardShouldPersistTaps="handled"
              onContentSizeChange={() => scroll.current?.scrollToEnd({ animated: true })}
            >
              <Text style={chat.respuesta}>
                Preguntame cómo usar SIGA, pedime un resumen del potrero actual o consultá tareas y
                observaciones.
              </Text>
              {mensajes.map((mensaje, i) => (
                <View key={i} style={chat.grupo}>
                  <Text style={chat.pregunta}>{mensaje.pregunta}</Text>
                  <View style={chat.respuesta}>
                    <Text>{mensaje.respuesta.texto}</Text>
                    <Text style={estilos.detalle}>
                      {mensaje.respuesta.modo === 'gemini'
                        ? 'Interpretación: Gemini · resultados verificados por SIGA'
                        : 'Búsqueda por reglas de SIGA'}
                    </Text>
                    {mensaje.respuesta.fuentes.map((fuente, j) => (
                      <View style={chat.fuente} key={j}>
                        <Text style={estilos.nombre}>{fuente.titulo}</Text>
                        <Text style={estilos.detalle}>{fuente.detalle}</Text>
                        {!!fuente.registrada && (
                          <>
                            <Text style={estilos.detalle}>Registrada: {fuente.registrada} (Uruguay)</Text>
                            <Text style={estilos.detalle}>
                              Recibida por SIGA: {fuente.recibida} (Uruguay)
                            </Text>
                          </>
                        )}
                        {!!fuente.observacionId ? (
                          <>
                            <Boton
                              texto="Ver observación"
                              secundario
                              ocupado={ocupado}
                              onPress={() => abrirRegistro(fuente)}
                            />
                            {detalles[fuente.observacionId] && (
                              <View style={chat.fuente}>
                                <Text style={estilos.nombre}>{detalles[fuente.observacionId].tipo}</Text>
                                <Text>{detalles[fuente.observacionId].descripcion}</Text>
                                <Text style={estilos.detalle}>
                                  {detalles[fuente.observacionId].campana} ·{' '}
                                  {detalles[fuente.observacionId].potrero}
                                </Text>
                                {!detalles[fuente.observacionId].activa && (
                                  <Text style={estilos.detalle}>Observación inactiva</Text>
                                )}
                              </View>
                            )}
                            {(fuente.fotosDemo ?? []).map((id) => (
                              <View key={id} style={chat.fuente}>
                                <Text style={estilos.detalle}>Imagen ficticia de demo</Text>
                                <Boton
                                  texto="Analizar foto"
                                  secundario
                                  ocupado={ocupado}
                                  onPress={() => analizarFoto(id)}
                                />
                                {fotos[id] && (
                                  <>
                                    <Image
                                      accessibilityLabel="Imagen original de demo"
                                      source={{ uri: 'data:image/png;base64,' + fotos[id].original }}
                                      style={chat.foto}
                                      resizeMode="contain"
                                    />
                                    <Text accessibilityLiveRegion="polite">{fotos[id].mensaje}</Text>
                                    {fotos[id].analisis && (
                                      <>
                                        <Text>Qué se ve: {fotos[id].analisis.queSeVe}</Text>
                                        <Text>Qué no se puede concluir: {fotos[id].analisis.limites}</Text>
                                        <Text>Qué revisar: {fotos[id].analisis.revisar}</Text>
                                      </>
                                    )}
                                  </>
                                )}
                              </View>
                            ))}
                          </>
                        ) : fuente.campanaId ? (
                          <>
                            <Boton
                              texto={
                                fuente.tareaId
                                  ? 'Ver tarea'
                                  : fuente.etiqueta === 'Ver costos'
                                    ? 'Ver costos'
                                    : 'Ver campaña'
                              }
                              secundario
                              ocupado={ocupado}
                              onPress={() => abrirFuente(fuente)}
                            />
                            {detalleFuentes[fuente.ruta] && (
                              <View style={chat.fuente}>
                                <Text style={estilos.nombre}>{detalleFuentes[fuente.ruta].titulo}</Text>
                                <Text>{detalleFuentes[fuente.ruta].detalle}</Text>
                              </View>
                            )}
                          </>
                        ) : (
                          <Text style={estilos.detalle}>
                            {fuente.etiqueta
                              ? fuente.etiqueta + ' · desde la web'
                              : 'Fuente: cuaderno de campaña'}
                          </Text>
                        )}
                      </View>
                    ))}
                    {!!mensaje.pendientes?.length && (
                      <View style={chat.fuente}>
                        <Text style={estilos.nombre}>Cola de este dispositivo al consultar</Text>
                        {mensaje.pendientes.map((p) => (
                          <View key={p.id} style={chat.fuente}>
                            <Text style={estilos.nombre}>Pendiente · {p.descripcion}</Text>
                            <Text style={estilos.detalle}>
                              {p.potrero ? p.potrero + ' · ' : ''}
                              {p.campana}
                            </Text>
                            <Text style={estilos.detalle}>Registrada: {p.registrada} (Uruguay)</Text>
                            <Text style={estilos.detalle}>
                              {mensaje.respuesta.recibidas?.includes(p.id)
                                ? 'SIGA recibió este identificador. La cola local aún espera confirmación.'
                                : 'Recepción por SIGA sin confirmar.'}
                            </Text>
                          </View>
                        ))}
                      </View>
                    )}
                  </View>
                </View>
              ))}
              {ocupado && (
                <Text accessibilityLiveRegion="polite" style={chat.respuesta}>
                  Consultando SIGA…
                </Text>
              )}
            </ScrollView>
            {!compacto && (
              <View style={chat.sugerencias}>
                <Boton
                  texto="Mis tareas"
                  secundario
                  ocupado={ocupado || cargandoContexto}
                  onPress={() => consultar('¿Qué tareas me quedan?')}
                />
                <Boton
                  texto="Observaciones"
                  secundario
                  ocupado={ocupado || cargandoContexto}
                  onPress={() => consultar('¿Qué observaciones hay en este potrero?')}
                />
                <Boton
                  texto="Resumen del potrero"
                  secundario
                  ocupado={ocupado || cargandoContexto}
                  onPress={() => consultar('Resumime este potrero')}
                />
              </View>
            )}
            {!!error && <Text style={estilos.error}>{error}</Text>}
            <View style={chat.formulario}>
              <TextInput
                accessibilityLabel="Escribí tu pregunta"
                placeholder="Escribí tu pregunta…"
                maxLength={300}
                style={[estilos.campo, chat.entrada]}
                onFocus={() => setEscribiendo(true)}
                onBlur={() => setEscribiendo(false)}
                value={pregunta}
                onChangeText={setPregunta}
                onSubmitEditing={() => consultar(pregunta)}
              />
              <Boton
                texto="Enviar"
                ocupado={ocupado || cargandoContexto || !pregunta.trim()}
                onPress={() => consultar(pregunta)}
              />
            </View>
          </KeyboardAvoidingView>
        </SafeAreaView>
      </Modal>
    </>
  );
}

const chat = StyleSheet.create({
  barra: {
    alignItems: 'flex-end',
    paddingHorizontal: 18,
    paddingVertical: 8,
    borderTopWidth: 1,
    borderColor: '#d3d3bf',
  },
  espacioBoton: { height: 48 },
  boton: {
    minHeight: 48,
    justifyContent: 'center',
    borderRadius: 40,
    backgroundColor: '#244437',
    paddingHorizontal: 16,
    elevation: 3,
  },
  botonTexto: { color: '#fff', fontWeight: 'bold' },
  pantalla: { flex: 1, backgroundColor: '#f5f3e8' },
  cuerpo: { flex: 1, padding: 12, gap: 8 },
  cabecera: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  contexto: { gap: 4, paddingBottom: 6, borderBottomWidth: 1, borderColor: '#d3d3bf' },
  selector: { maxHeight: 150 },
  mensajes: { flex: 1, minHeight: 0 },
  contenido: { gap: 8, paddingVertical: 8 },
  grupo: { gap: 6 },
  pregunta: {
    alignSelf: 'flex-end',
    backgroundColor: '#244437',
    color: '#fff',
    padding: 10,
    borderRadius: 10,
  },
  respuesta: { backgroundColor: '#fff', padding: 12, borderRadius: 10, color: '#244437' },
  fuente: { borderTopWidth: 1, borderColor: '#d3d3bf', marginTop: 8, paddingTop: 8 },
  foto: { width: '100%', height: 180, borderRadius: 6, marginVertical: 6 },
  sugerencias: { flexDirection: 'row', flexWrap: 'wrap', gap: 6 },
  formulario: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  entrada: { flex: 1 },
});
