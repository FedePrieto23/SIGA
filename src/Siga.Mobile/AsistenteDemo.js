import { useState } from 'react';
import { Image, Text, View } from 'react-native';
import { pedir } from './api';

export default function AsistenteDemo({ sesion, Boton, estilos }) {
  const [resultado, setResultado] = useState(null);
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState('');

  async function consultar() {
    setOcupado(true);
    setError('');
    try {
      setResultado(await pedir('/api/asistente/demo', { token: sesion.token }));
    } catch (e) {
      setError(e.message);
    } finally {
      setOcupado(false);
    }
  }

  return (
    <View style={estilos.formulario}>
      <Text accessibilityRole="header" style={estilos.subtitulo}>Asistente de observaciones</Text>
      <Text style={estilos.detalle}>
        Demo con una imagen ficticia y respuesta predefinida. La inteligencia artificial está desactivada.
      </Text>
      <Boton texto="Consultar ejemplo de hoja" secundario ocupado={ocupado} onPress={consultar} />
      {!!error && <Text style={estilos.error}>{error}</Text>}
      {resultado && (
        <>
          <Text style={estilos.nombre}>{resultado.ejemplo}</Text>
          <Image accessibilityLabel="Ilustración ficticia de una hoja" source={{ uri: resultado.imagen }}
            style={{ width: '100%', height: 180 }} resizeMode="contain" />
          <Text style={estilos.detalle}>Qué se ve: {resultado.descripcion}</Text>
          <Text style={estilos.detalle}>Qué no se puede concluir: {resultado.limites}</Text>
          <Text style={estilos.detalle}>Qué revisar en campo: {resultado.revision}</Text>
          <Boton texto="Cerrar ejemplo" secundario onPress={() => setResultado(null)} />
        </>
      )}
    </View>
  );
}
