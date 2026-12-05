const base = process.env.EXPO_PUBLIC_SIGA_API_URL?.replace(/\/+$/, '');

export async function pedir(ruta, { token, datos } = {}) {
  if (!base) throw new Error('Configurá EXPO_PUBLIC_SIGA_API_URL para conectar con SIGA.');
  const headers = { Accept: 'application/json' };
  if (token) headers.Authorization = `Bearer ${token}`;
  if (datos) headers['Content-Type'] = 'application/json';

  let respuesta;
  try {
    respuesta = await fetch(`${base}${ruta}`, {
      credentials: 'omit',
      headers,
      method: datos ? 'POST' : 'GET',
      body: datos ? JSON.stringify(datos) : undefined,
    });
  } catch {
    throw new Error('No se pudo conectar con SIGA. Revisá la conexión y que la API esté iniciada.');
  }

  if (respuesta.status === 401)
    throw new Error(token ? 'La sesión venció. Volvé a ingresar.' : 'Revisá el correo y la contraseña.', { cause: 401 });
  if (respuesta.status === 403 || respuesta.status === 404)
    throw new Error('No tenés acceso a este registro.');
  if (respuesta.status === 400 && !token)
    throw new Error('Revisá el correo y la contraseña.');
  if (!respuesta.ok) throw new Error('SIGA no pudo completar la consulta. Probá de nuevo.');
  return respuesta.json();
}
