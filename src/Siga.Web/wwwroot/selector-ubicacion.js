let cargandoLeaflet;

function cargarLeaflet() {
    if (globalThis.L)
        return Promise.resolve(globalThis.L);

    cargandoLeaflet ??= new Promise((resolve, reject) => {
        const script = document.createElement('script');
        script.src = '/vendor/leaflet/leaflet.js';
        script.onload = () => globalThis.L ? resolve(globalThis.L) : reject(new Error('Leaflet no está disponible.'));
        script.onerror = () => {
            script.remove();
            reject(new Error('No se pudo abrir el mapa.'));
        };
        document.head.append(script);
    }).catch(error => {
        cargandoLeaflet = undefined;
        throw error;
    });

    return cargandoLeaflet;
}

const puntoValido = (latitud, longitud) =>
    Number.isFinite(latitud) && Math.abs(latitud) <= 90 &&
    Number.isFinite(longitud) && Math.abs(longitud) <= 180;

export async function crearSelector(contenedor, referencia, latitud, longitud) {
    const L = await cargarLeaflet();
    const hayPunto = puntoValido(latitud, longitud);
    const mapa = L.map(contenedor, { maxZoom: 19 }).setView(hayPunto ? [latitud, longitud] : [-32.8, -56], hayPunto ? 15 : 7);
    let marca;
    let base;
    let avisoBaseMostrado = false;

    const Cuadricula = L.GridLayer.extend({
        createTile(coords) {
            const tile = document.createElement('canvas');
            tile.width = tile.height = 256;
            const ctx = tile.getContext('2d');
            ctx.strokeStyle = '#c9cbb6';
            ctx.strokeRect(0, 0, 256, 256);
            ctx.fillStyle = '#686d5b';
            ctx.font = '12px monospace';
            const esquina = mapa.unproject(L.point(coords.x * 256, coords.y * 256), coords.z);
            ctx.fillText(`${esquina.lat.toFixed(4)} / ${esquina.lng.toFixed(4)}`, 10, 20);
            return tile;
        }
    });

    new Cuadricula({ attribution: 'Cuadrícula local · WGS84' }).addTo(mapa);
    L.control.scale({ imperial: false }).addTo(mapa);

    function mostrar(lat, lng, centrar = true) {
        if (!puntoValido(lat, lng)) {
            marca?.remove();
            marca = undefined;
            return;
        }

        const punto = L.latLng(lat, lng);
        const anterior = marca?.getLatLng();
        if (!marca) {
            marca = L.circleMarker(punto, {
                radius: 9,
                color: '#33422a',
                fillColor: '#617d4e',
                fillOpacity: 1,
                interactive: false
            }).addTo(mapa);
        } else {
            marca.setLatLng(punto);
        }

        if (centrar && (!anterior || !anterior.equals(punto)))
            mapa.setView(punto, Math.max(mapa.getZoom(), 13));
    }

    mostrar(latitud, longitud, false);
    mapa.on('click', e => {
        const punto = mapa.wrapLatLng(e.latlng);
        const lat = Number(punto.lat.toFixed(7));
        const lng = Number(punto.lng.toFixed(7));
        mostrar(lat, lng, false);
        referencia.invokeMethodAsync('Seleccionar', lat, lng).catch(() => {});
    });

    return {
        mostrar,
        cargarBase() {
            if (base)
                return;

            base = L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
                maxZoom: 19,
                attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
            }).on('tileerror', () => {
                if (avisoBaseMostrado)
                    return;

                avisoBaseMostrado = true;
                referencia.invokeMethodAsync('BaseNoDisponible').catch(() => {});
            }).addTo(mapa);
            base.bringToFront();
        },
        quitar() {
            mapa.remove();
        }
    };
}
