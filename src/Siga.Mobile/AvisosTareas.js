import { useEffect, useRef, useState } from 'react';
import { AppState, Text, View } from 'react-native';
import { pedir } from './api';
import { guardarAvisosLeidos, leerAvisosLeidos } from './campoLocal';

export default function AvisosTareas({ sesion, Boton, estilos }) {
  const [avisos, setAvisos] = useState([]);
  const [error, setError] = useState('');
  const leyendo = useRef(false);
  const leidos = useRef(null);
  const marcando = useRef(false);

  useEffect(() => {
    let vigente = true;

    async function consultar() {
      if (leyendo.current || AppState.currentState === 'background') return;

      leyendo.current = true;

      try {
        if (leidos.current === null) leidos.current = await leerAvisosLeidos(sesion.id);

        const tareas = await pedir('/api/movil/tareas/asignadas', { token: sesion.token });

        if (vigente) setAvisos(tareas.filter((tarea) => !leidos.current.includes(tarea.id)));
      } catch {
      } finally {
        leyendo.current = false;
      }
    }

    consultar();
    const intervalo = setInterval(consultar, 15000);
    const escucha = AppState.addEventListener('change', (estado) => {
      if (estado === 'active') consultar();
    });

    return () => {
      vigente = false;
      clearInterval(intervalo);
      escucha.remove();
    };
  }, [sesion.id, sesion.token]);

  async function marcarLeido(id) {
    if (marcando.current) return;

    marcando.current = true;

    try {
      const ids = [...new Set([...leidos.current, id])];
      await guardarAvisosLeidos(sesion.id, ids);
      leidos.current = ids;
      setAvisos((actuales) => actuales.filter((aviso) => aviso.id !== id));
      setError('');
    } catch {
      setError('No se pudo guardar la lectura. Volvé a intentar.');
    } finally {
      marcando.current = false;
    }
  }

  if (!avisos.length) return null;

  return (
    <View style={estilos.formulario}>
      <Text accessibilityRole="header" style={estilos.subtitulo}>
        Tareas asignadas a vos
      </Text>
      {avisos.map((aviso) => (
        <View key={aviso.id} style={estilos.tarjeta}>
          <Text accessibilityLiveRegion="polite" style={estilos.nombre}>
            Nueva tarea: {aviso.tipo}
          </Text>
          <Text style={estilos.detalle}>
            {aviso.establecimiento} · {aviso.potrero} · {aviso.campana}
          </Text>
          <Text style={estilos.detalle}>
            Entrá a esta campaña y tocá Actualizar tareas para ver la asignación.
          </Text>
          <Boton texto="Marcar como leído" secundario onPress={() => marcarLeido(aviso.id)} />
        </View>
      ))}
      {!!error && <Text style={estilos.error}>{error}</Text>}
    </View>
  );
}
