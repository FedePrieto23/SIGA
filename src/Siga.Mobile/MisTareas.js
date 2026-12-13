import { useCallback, useEffect, useRef, useState } from 'react';
import { AppState, Text, View } from 'react-native';
import { pedir, falloTemporal } from './api';
import { guardarTareasAsignadas, leerTareasAsignadas } from './campoLocal';

export function useTareasAsignadas(sesion) {
  const cuenta = sesion?.id;
  const token = sesion?.token;
  const [estado, setEstado] = useState(null);
  const consulta = useRef(null);

  useEffect(() => {
    if (!cuenta || !token) {
      setEstado(null);
      return;
    }

    let vigente = true;
    let leyendo = false;
    let bloqueada = false;
    let cache = null;

    async function actualizar(manual = false) {
      if (!vigente || leyendo || AppState.currentState === 'background' || (bloqueada && !manual)) return;
      bloqueada = false;

      leyendo = true;

      try {
        const tareas = await pedir('/api/movil/tareas/asignadas', { token });
        if (!vigente) return;
        if (!Array.isArray(tareas)) throw new Error('SIGA no devolvió una lista válida.', { cause: 0 });

        cache = { tareas, fecha: new Date().toISOString() };
        setEstado({ cuenta, ...cache, desactualizada: false });

        try {
          await guardarTareasAsignadas(cuenta, cache);
        } catch {
          if (vigente)
            setEstado({
              cuenta,
              ...cache,
              desactualizada: false,
              error: 'No se pudo guardar la lista para usarla sin conexión.',
            });
        }
      } catch (e) {
        if (!vigente) return;

        if (falloTemporal(e.cause)) {
          setEstado({
            cuenta,
            ...cache,
            desactualizada: true,
            error: cache ? null : 'No hay una lista guardada. Conectate a SIGA para consultarla.',
          });
        } else {
          cache = null;
          bloqueada = true;
          setEstado({ cuenta, tareas: null, error: e.message });

          if ([401, 403, 404].includes(e.cause)) {
            await guardarTareasAsignadas(cuenta, null).catch(() => {});
          }
        }
      } finally {
        leyendo = false;
      }
    }

    async function iniciar() {
      try {
        cache = await leerTareasAsignadas(cuenta);
      } catch {}

      if (!vigente) return;

      if (cache) setEstado({ cuenta, ...cache, desactualizada: true });
      await actualizar();
    }

    consulta.current = actualizar;
    iniciar();

    const intervalo = setInterval(actualizar, 15000);
    const escucha = AppState.addEventListener('change', (estado) => {
      if (estado === 'active') actualizar();
    });

    return () => {
      vigente = false;
      consulta.current = null;
      clearInterval(intervalo);
      escucha.remove();
    };
  }, [cuenta, token]);

  const actualizar = useCallback(() => consulta.current?.(true), []);
  const actual = estado?.cuenta === cuenta ? estado : null;

  return {
    tareas: actual?.tareas ?? null,
    desactualizada: actual?.desactualizada,
    fecha: actual?.fecha,
    error: actual?.error,
    actualizar,
  };
}

export function fechaPrevista(fecha) {
  return fecha ? fecha.split('-').reverse().join('/') : 'No informada';
}

export default function MisTareas({ datos, alVer, Boton, estilos, ocupado }) {
  return (
    <View style={estilos.lista}>
      <Boton texto="Actualizar mis tareas" ligero ocupado={ocupado} onPress={datos.actualizar} />
      {datos.desactualizada && datos.tareas && (
        <Text accessibilityLiveRegion="polite" style={estilos.detalle}>
          Última lista guardada · puede estar desactualizada.
        </Text>
      )}
      {!!datos.error && (
        <Text accessibilityRole="alert" style={estilos.error}>
          {datos.error}
        </Text>
      )}
      {datos.tareas === null && !datos.error && <Text style={estilos.detalle}>Consultando tus tareas…</Text>}
      {datos.tareas?.length === 0 && <Text style={estilos.detalle}>No tenés tareas pendientes</Text>}
      {datos.tareas?.map((tarea) => (
        <View key={tarea.id} style={estilos.tarjeta} accessibilityLabel={'Tarea ' + tarea.tipo}>
          <Text style={estilos.antetitulo}>{tarea.estado?.toUpperCase()}</Text>
          <Text style={estilos.nombre}>{tarea.tipo}</Text>
          <Text style={estilos.detalle}>Fecha prevista: {fechaPrevista(tarea.fechaPrevista)}</Text>
          <Text style={estilos.detalle}>
            {tarea.campana} · {tarea.potrero}
          </Text>
          <Text style={estilos.detalle}>{tarea.establecimiento}</Text>
          <Boton
            texto="Ver tarea"
            accesibilidad={'Ver tarea: ' + tarea.tipo}
            ocupado={ocupado}
            onPress={() => alVer(tarea)}
          />
        </View>
      ))}
    </View>
  );
}
