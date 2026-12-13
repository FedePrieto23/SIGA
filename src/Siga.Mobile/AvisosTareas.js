import { useEffect, useRef, useState } from 'react';
import { Text, View } from 'react-native';
import { guardarAvisosLeidos, leerAvisosLeidos } from './campoLocal';

export default function AvisosTareas({ sesion, tareas, desactualizada, alVer, Boton, estilos, ocupado }) {
  const [leidos, setLeidos] = useState(null);
  const [error, setError] = useState('');
  const marcando = useRef(false);

  useEffect(() => {
    let vigente = true;

    leerAvisosLeidos(sesion.id)
      .then((ids) => {
        if (vigente) setLeidos(ids);
      })
      .catch(() => {
        if (vigente) setError('No se pudieron cargar los avisos leídos.');
      });

    return () => {
      vigente = false;
    };
  }, [sesion.id]);

  async function marcarLeido(id) {
    if (marcando.current || !leidos) return;

    marcando.current = true;

    try {
      const ids = [...new Set([...leidos, id])];
      await guardarAvisosLeidos(sesion.id, ids);
      setLeidos(ids);
      setError('');
    } catch {
      setError('No se pudo guardar la lectura. Volvé a intentar.');
    } finally {
      marcando.current = false;
    }
  }

  const avisos = leidos ? (tareas ?? []).filter((tarea) => !leidos.includes(tarea.id)) : [];

  if (!avisos.length && !error) return null;

  return (
    <View style={estilos.formulario}>
      <Text accessibilityRole="header" style={estilos.subtitulo}>
        Tareas asignadas a vos
      </Text>
      {desactualizada && <Text style={estilos.detalle}>Avisos de la última consulta.</Text>}
      {avisos.map((aviso) => (
        <View key={aviso.id} style={estilos.tarjeta} accessibilityLabel={'Aviso ' + aviso.tipo}>
          <Text accessibilityLiveRegion="polite" style={estilos.nombre}>
            Nueva tarea: {aviso.tipo}
          </Text>
          <Text style={estilos.detalle}>
            {aviso.establecimiento} · {aviso.potrero} · {aviso.campana}
          </Text>
          <Boton
            texto="Ver tarea"
            accesibilidad={'Ver tarea del aviso: ' + aviso.tipo}
            ocupado={ocupado}
            onPress={() => alVer(aviso)}
          />
          <Boton texto="Marcar como leído" secundario onPress={() => marcarLeido(aviso.id)} />
        </View>
      ))}
      {!!error && <Text style={estilos.error}>{error}</Text>}
    </View>
  );
}
