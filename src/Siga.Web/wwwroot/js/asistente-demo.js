export async function consultarEjemplo() {
  const respuesta = await fetch('/api/asistente/demo', { headers: { Accept: 'application/json' } });
  if (!respuesta.ok) throw new Error('No se pudo consultar el ejemplo.');
  return respuesta.json();
}
