async function leer(ruta) {
  const respuesta = await fetch(ruta, { headers: { Accept: 'application/json' }, cache: 'no-store' });
  if (!respuesta.ok) {
    const cuerpo = await respuesta.json().catch(() => null);
    throw new Error(cuerpo?.mensaje ?? 'No se pudo consultar SIGA.');
  }
  return respuesta.json();
}

export function potrerosChat() {
  return leer('/api/chat/potreros');
}

export function consultarChat(pregunta, potrero, campana) {
  const consulta = new URLSearchParams({ pregunta });
  if (potrero) consulta.set('potreroId', potrero);
  else if (campana) consulta.set('campanaId', campana);
  return leer('/api/chat/consulta?' + consulta.toString());
}
