import { useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import { SafeAreaProvider, SafeAreaView } from 'react-native-safe-area-context';
import { pedir } from './api';

function Boton({ texto, onPress, ocupado, secundario }) {
  return (
    <Pressable accessibilityRole="button" disabled={ocupado} onPress={onPress}
      style={[estilos.boton, secundario && estilos.secundario, ocupado && estilos.desactivado]}>
      <Text style={secundario ? estilos.textoSecundario : estilos.textoBoton}>{texto}</Text>
    </Pressable>
  );
}

function Directorio() {
  const [correo, setCorreo] = useState('');
  const [clave, setClave] = useState('');
  const [token, setToken] = useState(null);
  const [empresas, setEmpresas] = useState([]);
  const [establecimientos, setEstablecimientos] = useState([]);
  const [empresa, setEmpresa] = useState(null);
  const [ficha, setFicha] = useState(null);
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState('');

  function salir() {
    setToken(null);
    setEmpresas([]);
    setEmpresa(null);
    setEstablecimientos([]);
    setFicha(null);
    setClave('');
    setError('');
  }

  async function cargar(accion) {
    if (ocupado) return;
    setOcupado(true);
    setError('');
    try {
      await accion();
    } catch (e) {
      if (token && e.cause === 401) salir();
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
      const sesion = await pedir('/api/movil/sesion', { datos: { email: correo.trim(), password: clave } });
      const lista = await pedir('/api/empresas', { token: sesion.accessToken });
      setEmpresas(lista);
      setToken(sesion.accessToken);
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

  function volver() {
    setError('');
    if (ficha) setFicha(null);
    else setEmpresa(null);
  }

  return (
    <SafeAreaView style={estilos.pantalla}>
      <ScrollView contentContainerStyle={estilos.contenido} keyboardShouldPersistTaps="handled">
        <View style={estilos.cabecera}>
          <Text style={estilos.marca}>SIGA<Text style={estilos.punto}>.</Text></Text>
          {token && <Boton texto="Salir" secundario ocupado={ocupado} onPress={salir} />}
        </View>
        {empresa && <Boton texto={ficha ? '‹ Establecimientos' : '‹ Tus empresas'} secundario ocupado={ocupado} onPress={volver} />}
        <Text accessibilityRole="header" style={estilos.titulo}>
          {ficha?.establecimiento.nombre ?? empresa?.nombre ?? (token ? 'Tus empresas' : 'Ingresar a SIGA')}
        </Text>
        {!!error && <Text accessibilityRole="alert" style={estilos.error}>{error}</Text>}
        {ocupado && <ActivityIndicator accessibilityLabel="Cargando" color="#244437" />}
        {!token ? (
          <View style={estilos.formulario}>
            <Text style={estilos.etiqueta}>Correo electrónico</Text>
            <TextInput accessibilityLabel="Correo electrónico" style={estilos.campo} value={correo} onChangeText={setCorreo}
              keyboardType="email-address" autoComplete="email" autoCapitalize="none" autoCorrect={false} />
            <Text style={estilos.etiqueta}>Contraseña</Text>
            <TextInput accessibilityLabel="Contraseña" style={estilos.campo} value={clave} onChangeText={setClave}
              secureTextEntry autoComplete="current-password" onSubmitEditing={ingresar} />
            <Boton texto="Ingresar" ocupado={ocupado} onPress={ingresar} />
          </View>
        ) : ficha ? (
          <View style={estilos.lista}>
            <Text style={estilos.detalle}>{ficha.establecimiento.ubicacion}</Text>
            <Text accessibilityRole="header" style={estilos.subtitulo}>Potreros</Text>
            <Boton texto="Actualizar potreros" secundario ocupado={ocupado}
              onPress={() => abrirCampo(ficha.establecimiento)} />
            {!ficha.potreros.length && <Text style={estilos.detalle}>Todavía no hay potreros registrados.</Text>}
            {ficha.potreros.map(p => (
              <View key={p.id} style={estilos.tarjeta}>
                <Text style={estilos.nombre}>{p.nombre}</Text>
                <Text style={estilos.detalle}>{p.superficieHectareas.toLocaleString('es-UY')} ha · {p.activo ? 'Activo' : 'Inactivo'}</Text>
                <Text style={estilos.detalle}>{p.referenciaLimites}</Text>
              </View>
            ))}
          </View>
        ) : (
          <View style={estilos.lista}>
            {empresa && <Text accessibilityRole="header" style={estilos.subtitulo}>Establecimientos</Text>}
            {(empresa ? establecimientos : empresas).length === 0 && (
              <Text style={estilos.detalle}>{empresa ? 'No hay establecimientos disponibles.' : 'No tenés empresas asignadas.'}</Text>
            )}
            {(empresa ? establecimientos : empresas).map(item => (
              <Boton key={item.id} texto={item.nombre} secundario ocupado={ocupado}
                onPress={() => empresa ? abrirCampo(item) : abrirEmpresa(item)} />
            ))}
          </View>
        )}
      </ScrollView>
    </SafeAreaView>
  );
}

export default function App() {
  return <SafeAreaProvider><Directorio /></SafeAreaProvider>;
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
  campo: { backgroundColor: '#fbfaf4', minHeight: 48, borderWidth: 1, borderColor: '#978f78', borderRadius: 6, padding: 12, color: '#24382d', fontSize: 16 },
  boton: { backgroundColor: '#a33e27', borderRadius: 6, minHeight: 46, padding: 12, justifyContent: 'center' },
  secundario: { backgroundColor: '#fbfaf4', borderWidth: 1, borderColor: '#9b9f86' },
  desactivado: { opacity: 0.55 },
  textoBoton: { color: '#fff', fontWeight: '700', fontSize: 16, textAlign: 'center' },
  textoSecundario: { color: '#233f31', fontWeight: '600', fontSize: 16 },
  tarjeta: { backgroundColor: '#fbfaf4', borderRadius: 6, borderLeftWidth: 4, borderLeftColor: '#657f56', padding: 14, gap: 4 },
  nombre: { color: '#233f31', fontSize: 18, fontWeight: '700' },
  detalle: { color: '#465044', fontSize: 15 },
  error: { color: '#7e2b1b', backgroundColor: '#f5dfd4', padding: 12, borderRadius: 6 },
});
