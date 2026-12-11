const base = process.env.EXPO_PUBLIC_SIGA_API_URL?.replace(/\/+$/, '');

export const claveServidor = encodeURIComponent(base ?? 'sin-servidor');

export async function pedir(ruta, { token, datos } = {}) {
  if (!base) throw new Error('Configurá EXPO_PUBLIC_SIGA_API_URL para conectar con SIGA.');

  const headers = { Accept: 'application/json' };

  if (token) headers.Authorization = `Bearer ${token}`;
  if (datos) headers['Content-Type'] = 'application/json';

  const controlador = new AbortController();
  const limite = setTimeout(() => controlador.abort(), base.startsWith('https://') ? 90000 : 15000);
  let respuesta;

  try {
    respuesta = await fetch(`${base}${ruta}`, {
      signal: controlador.signal,
      credentials: 'omit',
      headers,
      method: datos ? 'POST' : 'GET',
      body: datos ? JSON.stringify(datos) : undefined,
    });

    if (respuesta.ok) return await respuesta.json();
  } catch {
    throw new Error('No se pudo conectar con SIGA. Revisá la conexión y que la API esté iniciada.', {
      cause: 0,
    });
  } finally {
    clearTimeout(limite);
  }

  if (respuesta.status === 401)
    throw new Error(token ? 'La sesión venció. Volvé a ingresar.' : 'Revisá el correo y la contraseña.', {
      cause: 401,
    });
  if (respuesta.status === 400 && !token) throw new Error('Revisá el correo y la contraseña.');
  if (!respuesta.ok) {
    const detalle = await respuesta.json().catch(() => null);
    const mensaje =
      respuesta.status === 403 || respuesta.status === 404
        ? 'No tenés acceso a este registro.'
        : 'SIGA no pudo completar la consulta. Probá de nuevo.';
    throw new Error(detalle?.mensaje ?? mensaje, { cause: respuesta.status });
  }
}

export function falloTemporal(codigo) {
  return codigo === 0 || codigo === 408 || codigo === 429 || codigo >= 500;
}
