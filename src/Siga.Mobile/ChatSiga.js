import { useRef, useState } from 'react';
import {
  KeyboardAvoidingView, Modal, Platform, Pressable, ScrollView, StyleSheet, Text, TextInput, View,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { pedir } from './api';

export default function ChatSiga({ sesion, potreroId, campanaId, Boton, estilos }) {
  const [abierto, setAbierto] = useState(false);
  const [pregunta, setPregunta] = useState('');
  const [mensajes, setMensajes] = useState([]);
  const [potreros, setPotreros] = useState([]);
  const [seleccion, setSeleccion] = useState(null);
  const [elegir, setElegir] = useState(false);
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState('');
  const scroll = useRef(null);
  const enviando = useRef(false);

  async function abrir() {
    setAbierto(true);
    setError('');
    try {
      setPotreros(await pedir('/api/chat/potreros', { token: sesion.token }));
    } catch (e) {
      setError(e.message);
    }
  }

  async function consultar(texto) {
    if (enviando.current || !texto.trim()) return;
    enviando.current = true;
    setOcupado(true);
    setError('');
    try {
      let ruta = '/api/chat/consulta?pregunta=' + encodeURIComponent(texto.trim());
      const id = seleccion?.id ?? potreroId;
      if (id) ruta += '&potreroId=' + id;
      else if (campanaId) ruta += '&campanaId=' + campanaId;
      const respuesta = await pedir(ruta, { token: sesion.token });
      setMensajes((anteriores) => [...anteriores, { pregunta: texto, respuesta }]);
      setPregunta('');
    } catch (e) {
      setError(e.message);
    } finally {
      enviando.current = false;
      setOcupado(false);
    }
  }

  return (
    <>
      <Pressable accessibilityRole="button" style={chat.boton} onPress={abrir}>
        <Text style={chat.botonTexto}>◌  Chat SIGA</Text>
      </Pressable>
      <Modal visible={abierto} animationType="slide" onRequestClose={() => setAbierto(false)}>
        <SafeAreaView style={chat.pantalla}>
          <KeyboardAvoidingView style={chat.cuerpo} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
            <View style={chat.cabecera}>
              <View><Text style={estilos.subtitulo}>Chat SIGA</Text><Text style={estilos.detalle}>Consultas de tus registros</Text></View>
              <Boton texto="Cerrar chat" secundario onPress={() => setAbierto(false)} />
            </View>
            <View style={chat.contexto}>
              <Text style={estilos.detalle}>Potrero para las observaciones</Text>
              <Boton texto={seleccion?.nombre ?? 'Usar potrero actual / elegir'} secundario onPress={() => setElegir(!elegir)} />
              {elegir && (
                <ScrollView style={chat.selector}>
                  <Boton texto="Usar el potrero actual" secundario onPress={() => { setSeleccion(null); setElegir(false); }} />
                  {potreros.map((p) => (
                    <Boton key={p.id} texto={p.nombre + ' · ' + p.establecimiento + ' · ' + p.empresa}
                      secundario onPress={() => { setSeleccion(p); setElegir(false); }} />
                  ))}
                </ScrollView>
              )}
              <Text style={estilos.detalle}>Análisis de fotos no disponible.</Text>
            </View>
            <ScrollView ref={scroll} style={chat.mensajes} contentContainerStyle={chat.contenido}
              keyboardShouldPersistTaps="handled" onContentSizeChange={() => scroll.current?.scrollToEnd({ animated: true })}>
              <Text style={chat.respuesta}>Consultá tus tareas pendientes o las observaciones de un potrero.</Text>
              {mensajes.map((mensaje, i) => (
                <View key={i} style={chat.grupo}>
                  <Text style={chat.pregunta}>{mensaje.pregunta}</Text>
                  <View style={chat.respuesta}>
                    <Text>{mensaje.respuesta.texto}</Text>
                    {mensaje.respuesta.fuentes.map((fuente, j) => (
                      <View style={chat.fuente} key={j}>
                        <Text style={estilos.nombre}>{fuente.titulo}</Text>
                        <Text style={estilos.detalle}>{fuente.detalle}</Text>
                        <Text style={estilos.detalle}>Fuente: cuaderno de campaña</Text>
                      </View>
                    ))}
                  </View>
                </View>
              ))}
              {ocupado && <Text accessibilityLiveRegion="polite" style={chat.respuesta}>Consultando SIGA…</Text>}
            </ScrollView>
            <View style={chat.sugerencias}>
              <Boton texto="Mis tareas" secundario ocupado={ocupado} onPress={() => consultar('¿Qué tareas me quedan?')} />
              <Boton texto="Observaciones" secundario ocupado={ocupado} onPress={() => consultar('¿Qué observaciones hay en este potrero?')} />
            </View>
            {!!error && <Text style={estilos.error}>{error}</Text>}
            <View style={chat.formulario}>
              <TextInput accessibilityLabel="Escribí tu pregunta" placeholder="Escribí tu pregunta…" maxLength={300}
                style={[estilos.campo, chat.entrada]} value={pregunta} onChangeText={setPregunta} onSubmitEditing={() => consultar(pregunta)} />
              <Boton texto="Enviar" ocupado={ocupado || !pregunta.trim()} onPress={() => consultar(pregunta)} />
            </View>
          </KeyboardAvoidingView>
        </SafeAreaView>
      </Modal>
    </>
  );
}

const chat = StyleSheet.create({
  boton: { position: 'absolute', right: 18, bottom: 18, borderRadius: 40, backgroundColor: '#244437', padding: 15, elevation: 5 },
  botonTexto: { color: '#fff', fontWeight: 'bold' },
  pantalla: { flex: 1, backgroundColor: '#f5f3e8' },
  cuerpo: { flex: 1, padding: 12, gap: 8 },
  cabecera: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  contexto: { gap: 4, paddingBottom: 6, borderBottomWidth: 1, borderColor: '#d3d3bf' },
  selector: { maxHeight: 150 },
  mensajes: { flex: 1 },
  contenido: { gap: 8, paddingVertical: 8 },
  grupo: { gap: 6 },
  pregunta: { alignSelf: 'flex-end', backgroundColor: '#244437', color: '#fff', padding: 10, borderRadius: 10 },
  respuesta: { backgroundColor: '#fff', padding: 12, borderRadius: 10, color: '#244437' },
  fuente: { borderTopWidth: 1, borderColor: '#d3d3bf', marginTop: 8, paddingTop: 8 },
  sugerencias: { flexDirection: 'row', flexWrap: 'wrap', gap: 6 },
  formulario: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  entrada: { flex: 1 },
});
