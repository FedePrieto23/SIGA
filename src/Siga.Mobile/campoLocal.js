import AsyncStorage from '@react-native-async-storage/async-storage';
import { claveServidor } from './api';

function prefijo(cuenta) {
  return `siga.campo.${claveServidor}.${encodeURIComponent(cuenta)}.`;
}

export async function leerPreparada(cuenta) {
  const raw = await AsyncStorage.getItem(prefijo(cuenta) + 'campana');

  return raw ? JSON.parse(raw) : null;
}

export function guardarPreparada(cuenta, campana) {
  return AsyncStorage.setItem(prefijo(cuenta) + 'campana', JSON.stringify(campana));
}

export async function leerPendientes(cuenta) {
  const inicio = prefijo(cuenta) + 'pendiente.';
  const claves = (await AsyncStorage.getAllKeys()).filter((clave) => clave.startsWith(inicio));
  const pendientes = await Promise.all(
    claves.map(async (clave) => JSON.parse(await AsyncStorage.getItem(clave))),
  );

  return pendientes
    .filter(Boolean)
    .sort((a, b) => (a.creado ?? a.datos.fechaOcurrencia).localeCompare(b.creado ?? b.datos.fechaOcurrencia));
}

export function guardarPendiente(cuenta, pendiente) {
  return AsyncStorage.setItem(
    prefijo(cuenta) + 'pendiente.' + pendiente.datos.operacionId,
    JSON.stringify(pendiente),
  );
}

export function confirmarPendiente(cuenta, operacionId) {
  return AsyncStorage.removeItem(prefijo(cuenta) + 'pendiente.' + operacionId);
}

export async function leerAvisosLeidos(cuenta) {
  const raw = await AsyncStorage.getItem(prefijo(cuenta) + 'avisos-leidos');

  return raw ? JSON.parse(raw) : [];
}

export function guardarAvisosLeidos(cuenta, ids) {
  return AsyncStorage.setItem(prefijo(cuenta) + 'avisos-leidos', JSON.stringify(ids));
}
