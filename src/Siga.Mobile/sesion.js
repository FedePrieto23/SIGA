import * as SecureStore from 'expo-secure-store';
import { Platform } from 'react-native';
import { claveServidor } from './api';

const clave = `siga.sesion.${claveServidor.replace(/[^a-zA-Z0-9_.-]/g, '_')}`;

export async function leerSesion() {
  const raw =
    Platform.OS === 'web' ? window.sessionStorage.getItem(clave) : await SecureStore.getItemAsync(clave);

  return raw ? JSON.parse(raw) : null;
}

export function guardarSesion(sesion) {
  if (Platform.OS === 'web') {
    if (sesion) window.sessionStorage.setItem(clave, JSON.stringify(sesion));
    else window.sessionStorage.removeItem(clave);

    return;
  }
  if (sesion)
    return SecureStore.setItemAsync(clave, JSON.stringify(sesion), {
      keychainAccessible: SecureStore.WHEN_UNLOCKED_THIS_DEVICE_ONLY,
    });

  return SecureStore.deleteItemAsync(clave);
}
