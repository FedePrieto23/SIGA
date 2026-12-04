async function consultar(ruta) {
    const respuesta = await fetch(ruta, { credentials: "same-origin", cache: "no-store" });
    if (!respuesta.ok) throw new Error("No se pudo consultar el catálogo.");
    return respuesta.json();
}

export async function cargar() {
    const [perfil, empresas] = await Promise.all([
        consultar("/api/perfil"),
        consultar("/api/empresas")
    ]);
    return { perfil, empresas };
}

export async function crear(empresa) {
    const { token } = await consultar("/api/csrf");
    const respuesta = await fetch("/api/empresas", {
        method: "POST",
        credentials: "same-origin",
        headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": token },
        body: JSON.stringify(empresa)
    });
    if (respuesta.ok) return null;
    const detalle = await respuesta.json().catch(() => ({}));
    return detalle.mensaje ?? "No se pudo guardar la empresa. Revisá los datos e intentá nuevamente.";
}
