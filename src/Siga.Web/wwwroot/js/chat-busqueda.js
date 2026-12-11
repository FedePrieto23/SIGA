const palabrasConsulta = new Set(
  'a al alguna algunas algun algunos ahora ayer de del donde el ella en esta estas este estos eso fue fueron ha han hay hace hoy la las le les lo los me mi mis no nos o por para poco que recibi recibida recibidas recibiste recibio recibieron recibido recibidos recien reciente recientes registro registros se si su te tu tus ultimo ultima ultimos ultimas una un unas unos y ya vos observacion observaciones observaste llego llegaron llegado envio enviaron envie enviada enviadas enviado enviados minutos minuto buscar busca buscame encontrar encontre muestra mostrame mostrar sabes saber puede podes confirmar confirmame cual cuales quiero potrero campana'.split(
    ' ',
  ),
);

const normalizar = (texto) =>
  texto
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase();
const palabras = (texto) => normalizar(texto).match(/[a-z0-9]+/g) ?? [];

function coincidePalabra(a, b) {
  if (a === b) return true;
  if (Math.min(a.length, b.length) < 4 || Math.abs(a.length - b.length) > 1) return false;
  if (a.length > b.length) [a, b] = [b, a];

  let i = 0;
  let j = 0;
  let diferencias = 0;

  while (i < a.length && j < b.length) {
    if (a[i] === b[j]) {
      i++;
      j++;
      continue;
    }
    if (++diferencias > 1) return false;
    if (a.length !== b.length) j++;
    else if (i + 1 < a.length && a[i] === b[j + 1] && a[i + 1] === b[j]) {
      i += 2;
      j += 2;
    } else {
      i++;
      j++;
    }
  }

  return diferencias + b.length - j <= 1;
}

export function buscarPendientes(lista, pregunta, potreroId, campanaId, limitarPotrero) {
  const texto = normalizar(pregunta);

  if (/\b(tareas?)\b/.test(texto) && !/\b(observaciones|observacion)\b/.test(texto)) return [];

  const reciente =
    /\b(recien|recientes?|ultimas?|ultimos?)\b/.test(texto) ||
    texto.includes('estos minutos') ||
    texto.includes('hace poco') ||
    texto.includes('hace unos minutos') ||
    /\bhace\s+\d+\s+minutos?\b/.test(texto);

  const preguntaHora = /\b(?:cuando|a que hora|en que momento)\b/.test(texto);
  if (!reciente && !preguntaHora && !/(observacion|llego|recib|envi|buscar)/.test(texto)) return [];
  if (/\b(analiz\w*|diagnostic\w*|describ\w*)\b/.test(texto) && /(foto|imagen|diagnostic)/.test(texto))
    return [];

  const consulta = preguntaHora
    ? texto.replace(/\b(?:cuando|a que hora|en que momento|ocurr\w*|suced\w*|recepcion\w*)\b/g, '')
    : texto;
  const terminos = [
    ...new Set(palabras(consulta.replace(/\b\d+\s+minutos?\b/g, '')).filter((p) => !palabrasConsulta.has(p))),
  ];
  const limitar =
    limitarPotrero ||
    texto.includes('este potrero') ||
    texto.includes('esta campana') ||
    (!reciente && !terminos.length);

  return lista
    .filter((p) => {
      if (
        limitar &&
        (potreroId || campanaId) &&
        !(potreroId && p.potreroId === potreroId) &&
        !(campanaId && p.campanaId === campanaId)
      )
        return false;

      return terminos.every((t) => palabras(p.descripcion).some((p) => coincidePalabra(t, p)));
    })
    .slice(0, 20);
}

export function fechaUruguay(instante) {
  if (!instante) return 'No informada';

  return new Date(instante).toLocaleString('es-UY', {
    timeZone: 'America/Montevideo',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hour12: false,
  });
}
