// Dos almacenes: catálogos por cuenta y operaciones con un UUID estable.
const abierto = new Promise((resolve, reject) => {
  const r = indexedDB.open('SIGA-Campo', 1);
  r.onupgradeneeded = () => {
    r.result.createObjectStore('meta', { keyPath: 'key' });
    r.result.createObjectStore('operaciones', { keyPath: 'id' });
  };
  r.onsuccess = () => resolve(r.result);
  r.onerror = () => reject(r.error);
});
export async function guardar(almacen, valor) {
  const db = await abierto;
  return new Promise((resolve, reject) => {
    const tx = db.transaction(almacen, 'readwrite');
    tx.objectStore(almacen).put(valor);
    tx.oncomplete = () => resolve();
    tx.onerror = () => reject(tx.error);
    tx.onabort = () => reject(tx.error || Error('No se confirmó el guardado local.'));
  });
}
export async function leer(almacen, clave) {
  const db = await abierto;
  return new Promise((resolve, reject) => {
    const r = db.transaction(almacen).objectStore(almacen).get(clave);
    r.onsuccess = () => resolve(r.result);
    r.onerror = () => reject(r.error);
  });
}
export async function listar() {
  const db = await abierto;
  return new Promise((resolve, reject) => {
    const r = db.transaction('operaciones').objectStore('operaciones').getAll();
    r.onsuccess = () => resolve(r.result);
    r.onerror = () => reject(r.error);
  });
}
