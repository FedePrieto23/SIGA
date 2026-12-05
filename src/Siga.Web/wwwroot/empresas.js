export async function consultar(ruta) {
    const respuesta = await fetch(ruta, { credentials: "same-origin", cache: "no-store" });
    if (!respuesta.ok) throw new Error("No se pudo consultar el catálogo.");
    return respuesta.json();
}

export async function guardar(ruta, metodo, datos) {
    return (await guardarConResultado(ruta, metodo, datos)).error;
}

export async function guardarConResultado(ruta, metodo, datos) {
    const { token } = await consultar("/api/csrf");
    const respuesta = await fetch(ruta, {
        method: metodo,
        credentials: "same-origin",
        headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": token },
        body: JSON.stringify(datos)
    });
    if (respuesta.ok) {
        const creado = respuesta.status === 201 ? await respuesta.json() : null;
        return { id: creado?.id ?? null, error: null };
    }
    const detalle = await respuesta.json().catch(() => ({}));
    return { id: null, error: detalle.mensaje ?? "No se pudo guardar el registro. Revisá los datos e intentá nuevamente." };
}
