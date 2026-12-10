using Siga.Api.Repositories;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Siga.Web.Data;
using Siga.Web.Models;
using Siga.Web.Services;

var archivo = Path.Combine(Path.GetTempPath(), "siga-check-" + Guid.NewGuid() + ".db");
var respaldo = Path.Combine(Path.GetTempPath(), "siga-respaldo-check-" + Guid.NewGuid() + ".zip");
var services = new ServiceCollection();
services.AddLogging();
services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite($"Data Source={archivo}"));
services.AddIdentityCore<ApplicationUser>(options => options.Stores.SchemaVersion = IdentitySchemaVersions.Version3)
    .AddEntityFrameworkStores<ApplicationDbContext>();
using var provider = services.BuildServiceProvider();
var factory = provider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
var servicio = new CatalogoService(factory, new EmpresasRepository(factory), new PotrerosRepository());
var comprobaciones = 0;
void Bien(bool condicion, string mensaje) { if (!condicion) throw new Exception(mensaje); comprobaciones++; Console.WriteLine("OK " + mensaje); }
async Task Rechaza(Func<Task> accion, int estado, string mensaje)
{
    try
    {
        await accion();
        throw new Exception("La operación debió rechazarse: " + mensaje);
    }
    catch (ReglaException e) { Bien(e.Estado == estado, mensaje); }
}
ClaimsPrincipal Actor(string id) => new(new ClaimsIdentity(
    [new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Name, id + "@prueba.local")], "Pruebas"));

try
{
    await using (var db = factory.CreateDbContext())
    {
        await db.Database.MigrateAsync();
        db.Users.AddRange(
            new ApplicationUser { Id = "admin", UserName = "admin", AdministradorPlataforma = true },
            new ApplicationUser { Id = "otro", UserName = "otro", AdministradorPlataforma = true },
            new ApplicationUser { Id = "tecnico", UserName = "tecnico" },
            new ApplicationUser { Id = "operario", UserName = "operario" },
            new ApplicationUser { Id = "contratista", UserName = "contratista" });
        await db.SaveChangesAsync();
        await db.Database.OpenConnectionAsync();
        using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = "select sqlite_version()";
        var version = (string)(await cmd.ExecuteScalarAsync())!;
        Bien(Version.Parse(version) >= new Version(3, 50, 2), "Motor SQLite actualizado: " + version);
    }
    var admin = Actor("admin");
    var otro = Actor("otro");
    var tecnico = Actor("tecnico");
    var operario = Actor("operario");
    var contratista = Actor("contratista");
    var empresa = await servicio.CrearEmpresa(admin, new()
    {
        Nombre = "Empresa de prueba"
    });
    var privada = await servicio.CrearEmpresa(otro, new()
    {
        Nombre = "Empresa ajena"
    });
    Bien((await servicio.Empresas(admin)).Count == 1, "Cada usuario lista solo sus empresas");
    await Rechaza(async () => { await servicio.Empresa(admin, privada); }, 404, "El administrador de plataforma no obtiene acceso implícito a otra empresa");
    await Rechaza(async () => { await servicio.CrearEmpresa(tecnico, new() { Nombre = "No permitida" }); }, 403, "Crear empresas requiere permiso de plataforma");
    await Rechaza(async () => { await servicio.Empresas(new()); }, 401, "Una identidad anónima no consulta datos");

    EstablecimientoInput Campo(string nombre) => new()
    {
        Nombre = nombre,
        Ubicacion = "Soriano",
        Responsable = "Contacto",
        SuperficieHectareas = 200
    };
    var establecimiento = await servicio.GuardarEstablecimiento(admin, empresa, null, Campo("La prueba"));
    var noAsignado = await servicio.GuardarEstablecimiento(admin, empresa, null, Campo("Otro campo"));
    var campoPrivado = await servicio.GuardarEstablecimiento(otro, privada, null, Campo("La prueba"));
    Bien(campoPrivado != establecimiento, "El mismo nombre puede existir en empresas distintas");
    await Rechaza(async () => { await servicio.GuardarEstablecimiento(otro, empresa, null, Campo("Intruso")); }, 404, "No se puede crear en una empresa ajena");
    await Rechaza(async () => { await servicio.GuardarEstablecimiento(admin, empresa, null, Campo("  la prueba  ")); }, 409, "Los nombres repetidos se controlan sin espacios ni diferencias de mayúsculas");
    var invalido = Campo("Área inválida");
    invalido.SuperficieHectareas = 0;
    await Rechaza(async () => { await servicio.GuardarEstablecimiento(admin, empresa, null, invalido); }, 400, "La superficie debe ser positiva");

    await using (var db = factory.CreateDbContext())
    {
        db.PertenenciasEmpresa.Add(new()
        {
            UsuarioId = "tecnico",
            EmpresaId = empresa,
            Rol = RolEmpresa.Agronomo
        });
        db.AsignacionesEstablecimiento.Add(new()
        {
            UsuarioId = "tecnico",
            EstablecimientoId = establecimiento
        });
        db.PertenenciasEmpresa.Add(new()
        {
            UsuarioId = "operario",
            EmpresaId = empresa,
            Rol = RolEmpresa.Operario
        });
        db.PertenenciasEmpresa.Add(new()
        {
            UsuarioId = "contratista",
            EmpresaId = empresa,
            Rol = RolEmpresa.Contratista
        });
        db.AsignacionesEstablecimiento.Add(new()
        {
            UsuarioId = "operario",
            EstablecimientoId = establecimiento
        });
        db.AsignacionesEstablecimiento.Add(new()
        {
            UsuarioId = "contratista",
            EstablecimientoId = establecimiento
        });
        await db.SaveChangesAsync();
    }
    Bien((await servicio.Establecimientos(tecnico, empresa)).Count == 1, "El técnico solo ve establecimientos asignados");
    await Rechaza(async () => { await servicio.Establecimiento(tecnico, noAsignado); }, 404, "No se abre por Id un establecimiento no asignado");
    await Rechaza(async () => { await servicio.GuardarEstablecimiento(tecnico, empresa, null, Campo("Sin permiso")); }, 403, "El acceso de consulta no puede modificar el catálogo");

    PotreroInput Lote(string nombre) => new()
    {
        Nombre = nombre,
        SuperficieHectareas = 10.25m,
        ReferenciaLimites = "Camino al norte"
    };
    var conLatitud = Lote("GPS incompleto");
    conLatitud.Latitud = -33;
    await Rechaza(async () => { await servicio.GuardarPotrero(admin, establecimiento, null, conLatitud); }, 400, "No se admite una coordenada incompleta");
    var fueraRango = Lote("GPS inválido");
    fueraRango.Latitud = 95;
    fueraRango.Longitud = -57;
    await Rechaza(async () => { await servicio.GuardarPotrero(admin, establecimiento, null, fueraRango); }, 400, "Las coordenadas fuera de rango se rechazan");
    var soloEspacios = Lote("  ");
    await Rechaza(async () => { await servicio.GuardarPotrero(admin, establecimiento, null, soloEspacios); }, 400, "Los nombres vacíos de espacios se rechazan");

    var potrero = await servicio.GuardarPotrero(admin, establecimiento, null, Lote("Potrero A"));
    Bien((await servicio.Potreros(tecnico, establecimiento)).Single().Id == potrero, "El técnico puede consultar los potreros de su establecimiento");
    var original = (await servicio.Potreros(admin, establecimiento)).Single();
    var editado = Lote("Potrero corregido");
    editado.Version = original.Version;
    editado.Motivo = "Corrección del nombre";
    await servicio.GuardarPotrero(admin, establecimiento, potrero, editado);
    await Rechaza(async () => { await servicio.GuardarPotrero(admin, establecimiento, potrero, editado); }, 409, "Una versión antigua no sobrescribe cambios recientes");
    var actual = (await servicio.Potreros(admin, establecimiento)).Single();
    Bien(actual.Nombre == "Potrero corregido", "El cambio válido se conserva");
    var historia = await servicio.Historia(admin, empresa);
    var cambio = historia.First(c => c.Entidad == "Potrero" && c.Accion == "Edición");
    Bien(cambio.AntesJson!.Contains("Potrero A") && cambio.DespuesJson.Contains("Potrero corregido") &&
         cambio.UsuarioId == "admin", "La auditoría conserva antes, después y autor");
    await Rechaza(async () => { await servicio.Historia(tecnico, empresa); }, 403, "La auditoría completa requiere administración de la empresa");
    var cantidadAntes = historia.Count;
    var intentoAjeno = Lote("Robo de Id");
    intentoAjeno.Version = actual.Version;
    intentoAjeno.Motivo = "Intento de modificación";
    await Rechaza(async () => { await servicio.GuardarPotrero(otro, campoPrivado, potrero, intentoAjeno); }, 404, "Un Id de potrero no se puede reutilizar desde otra empresa");
    Bien((await servicio.Historia(admin, empresa)).Count == cantidadAntes, "Los intentos rechazados no alteran datos ni crean cambios de negocio");

    var eActual = await servicio.Establecimiento(admin, establecimiento);
    await Rechaza(() => servicio.CambiarEstado(admin, "Establecimiento", establecimiento, new(eActual.Version, "Cierre del establecimiento")), 400, "No se inactiva un establecimiento que tiene potreros activos");
    await servicio.CambiarEstado(admin, "Potrero", potrero, new(actual.Version, "Potrero temporalmente en descanso"));
    var inactivo = (await servicio.Potreros(admin, establecimiento)).Single();
    Bien(!inactivo.Activo, "Inactivar conserva el potrero en la base");
    await Rechaza(async () => { await servicio.GuardarPotrero(admin, establecimiento, null, Lote("Potrero corregido")); }, 409, "El nombre de un potrero inactivo no se reutiliza perdiendo su identidad");
    await servicio.CambiarEstado(admin, "Establecimiento", establecimiento, new(eActual.Version, "Cierre temporal autorizado"));
    await Rechaza(() => servicio.CambiarEstado(admin, "Potrero", potrero, new(inactivo.Version, "Retomar el trabajo agrícola")), 400, "Primero debe reactivarse el establecimiento");
    var eInactivo = await servicio.Establecimiento(admin, establecimiento);
    await servicio.CambiarEstado(admin, "Establecimiento", establecimiento, new(eInactivo.Version, "Reapertura autorizada"));
    await servicio.CambiarEstado(admin, "Potrero", potrero, new(inactivo.Version, "Retomar el trabajo agrícola"));
    var nuevoServicio = new CatalogoService(factory, new EmpresasRepository(factory), new PotrerosRepository());
    Bien((await nuevoServicio.Potreros(admin, establecimiento)).Single().Activo, "Otro contexto recupera la información persistida y reactivada");
    await Rechaza(async () => await servicio.CambiarEstado(admin, "Potrero", potrero, new((await servicio.Potreros(admin, establecimiento)).Single().Version, "x")), 400, "Las correcciones requieren un motivo suficiente");

    // Ciclo de campaña: fechas, aislamiento, cierre, concurrencia e historia persistida.
    var noche = DateTimeOffset.Parse("2026-12-10T00:43:00Z");
    var aperturaNoche = new DateOnly(2026, 12, 9);
    Bien(FechaOperativa.Dia(noche) == aperturaNoche &&
        FechaOperativa.EnCampana(FechaOperativa.Dia(noche), aperturaNoche, noche),
        "Medianoche UTC: a las 21:43 de Uruguay la fecha sigue siendo la de apertura");
    var antesMedianoche = DateTimeOffset.Parse("2026-12-10T02:59:59Z");
    var medianoche = antesMedianoche.AddSeconds(1);
    Bien(FechaOperativa.Dia(antesMedianoche) == aperturaNoche &&
        FechaOperativa.Dia(medianoche) == aperturaNoche.AddDays(1) &&
        !FechaOperativa.EnCampana(FechaOperativa.Dia(medianoche), aperturaNoche, antesMedianoche) &&
        FechaOperativa.EnCampana(FechaOperativa.Dia(medianoche), aperturaNoche, medianoche),
        "Medianoche uruguaya: cambia el dia operativo y no se admite antes de tiempo");
    Bien(!FechaOperativa.EnCampana(FechaOperativa.Dia(noche), aperturaNoche.AddDays(1), noche) &&
        !FechaOperativa.OcurrenciaValida(noche.AddHours(1), noche),
        "La fecha anterior a la apertura y un instante realmente futuro se rechazan");
    var hoy = FechaOperativa.Hoy;
    CampanaInput Ciclo(string nombre) => new()
    {
        Nombre = nombre,
        Cultivo = "Soja",
        FechaInicio = hoy.AddDays(-20)
    };
    var futura = Ciclo("Futura");
    futura.FechaInicio = hoy.AddDays(1);
    await Rechaza(async () => { await servicio.GuardarCampana(admin, potrero, null, futura); }, 400, "No se abre una campaña con fecha futura");
    var sinCultivo = Ciclo("Sin cultivo");
    sinCultivo.Cultivo = "  ";
    await Rechaza(async () => { await servicio.GuardarCampana(admin, potrero, null, sinCultivo); }, 400, "El cultivo debe contener texto");
    var campanaId = await servicio.GuardarCampana(admin, potrero, null, Ciclo("Soja 2026"));
    Bien((await servicio.Campanas(tecnico, potrero)).Single().Id == campanaId, "El técnico asignado consulta campañas");
    await Rechaza(async () => { await servicio.Campanas(otro, potrero); }, 404, "Las campañas no se filtran a otra empresa");
    await Rechaza(async () => { await servicio.GuardarCampana(operario, potrero, null, Ciclo("Sin permiso")); }, 403, "El operario no abre campañas");
    await Rechaza(async () => { await servicio.GuardarCampana(admin, potrero, null, Ciclo("  soja 2026  ")); }, 409, "La campaña duplicada se detecta por potrero");
    var simultaneaId = await servicio.GuardarCampana(admin, potrero, null, Ciclo("Ensayo simultáneo"));
    Bien((await servicio.Campanas(admin, potrero)).Count == 2, "No se impone exclusividad entre campañas simultáneas pendiente de confirmar");
    var potActual = (await servicio.Potreros(admin, establecimiento)).Single();
    await Rechaza(() => servicio.CambiarEstado(admin, "Potrero", potrero, new(potActual.Version, "Descanso del potrero")), 400, "No se inactiva un potrero con campañas abiertas");
    var campana = (await servicio.Campanas(admin, potrero)).Single(c => c.Id == campanaId);
    var correccion = Ciclo("Soja 2026 corregida");
    correccion.Version = campana.Version;
    correccion.Motivo = "Corrección del nombre del ciclo";
    await servicio.GuardarCampana(admin, potrero, campanaId, correccion);
    await Rechaza(async () => { await servicio.GuardarCampana(admin, potrero, campanaId, correccion); }, 409, "Una corrección antigua no sobrescribe la campaña");
    campana = (await servicio.Campanas(admin, potrero)).Single(c => c.Id == campanaId);
    CierreCampanaInput Cierre() => new()
    {
        Version = campana.Version,
        FechaCierre = hoy,
        Resultado = "Cosecha",
        ProduccionKg = 4500.25m,
        Motivo = "Cosecha finalizada y pesada"
    };
    var cierreInvalido = Cierre();
    cierreInvalido.FechaCierre = hoy.AddDays(-21);
    await Rechaza(() => servicio.CerrarCampana(admin, potrero, campanaId, cierreInvalido), 400, "El cierre no puede preceder a la apertura");
    cierreInvalido = Cierre();
    cierreInvalido.FechaCierre = hoy.AddDays(1);
    await Rechaza(() => servicio.CerrarCampana(admin, potrero, campanaId, cierreInvalido), 400, "No se registra un cierre futuro");
    cierreInvalido = Cierre();
    cierreInvalido.ProduccionKg = -1;
    await Rechaza(() => servicio.CerrarCampana(admin, potrero, campanaId, cierreInvalido), 400, "No se guarda producción negativa");
    cierreInvalido = Cierre();
    cierreInvalido.ProduccionKg = null;
    await Rechaza(() => servicio.CerrarCampana(admin, potrero, campanaId, cierreInvalido), 400, "Cosecha exige declarar la producción");
    cierreInvalido = Cierre();
    cierreInvalido.Resultado = "Inventado";
    await Rechaza(() => servicio.CerrarCampana(admin, potrero, campanaId, cierreInvalido), 400, "No se acepta un resultado de cierre desconocido");
    cierreInvalido = Cierre();
    cierreInvalido.Resultado = "Pérdida";
    await Rechaza(() => servicio.CerrarCampana(admin, potrero, campanaId, cierreInvalido), 400, "Una pérdida sin cosecha no admite producción positiva");
    await Rechaza(() => servicio.CerrarCampana(operario, potrero, campanaId, Cierre()), 403, "Un operario no cierra campañas");
    var otroPotrero = await servicio.GuardarPotrero(admin, establecimiento, null, Lote("Otro lote"));
    await Rechaza(() => servicio.CerrarCampana(admin, otroPotrero, campanaId, Cierre()), 404, "Una campaña no se cierra desde otro potrero");
    await servicio.CerrarCampana(admin, potrero, campanaId, Cierre());
    await Rechaza(() => servicio.CerrarCampana(admin, potrero, campanaId, Cierre()), 409, "Repetir un cierre no duplica la operación");
    var cerrada = (await nuevoServicio.Campanas(admin, potrero)).Single(c => c.Id == campanaId);
    Bien(cerrada.FechaCierre == hoy && cerrada.ProduccionKg == 4500.25m && cerrada.ResultadoCierre == "Cosecha", "Otro contexto recupera cierre y kg exactos");
    correccion.Version = cerrada.Version;
    await Rechaza(async () => { await servicio.GuardarCampana(admin, potrero, campanaId, correccion); }, 400, "La campaña cerrada se conserva sin edición silenciosa");
    var simultanea = (await servicio.Campanas(admin, potrero)).Single(c => c.Id == simultaneaId);
    await servicio.CerrarCampana(admin, potrero, simultaneaId, new()
    {
        Version = simultanea.Version,
        FechaCierre = hoy,
        Resultado = "Pérdida",
        Motivo = "Pérdida total por sequía"
    });
    Bien((await servicio.Campanas(admin, potrero)).Single(c => c.Id == simultaneaId).ProduccionKg == 0, "Una pérdida sin cosecha se guarda con producción cero");
    var cierreAuditado = (await servicio.Historia(admin, empresa)).Single(c => c.Entidad == "Campaña" && c.RegistroId == campanaId && c.Accion == "Cierre");
    Bien(cierreAuditado.AntesJson!.Contains("\"FechaCierre\":null") && cierreAuditado.DespuesJson.Contains("4500.25") && cierreAuditado.UsuarioId == "admin", "Cerrar conserva valores anteriores, resultado y autor");
    await servicio.CambiarEstado(admin, "Potrero", potrero, new(potActual.Version, "Descanso luego de cerrar los ciclos"));
    Bien((await servicio.Campanas(admin, potrero)).Count == 2, "Inactivar el potrero conserva la consulta de sus campañas cerradas");
    await Rechaza(async () => { await servicio.GuardarCampana(admin, potrero, null, Ciclo("No activa")); }, 400, "No se abre campaña en un potrero inactivo");

    var cicloTrabajo = await servicio.GuardarCampana(tecnico, otroPotrero, null, Ciclo("Recorrido completo"));
    Bien((await servicio.Cuaderno(tecnico, cicloTrabajo)).PuedeGestionar, "Agronomía gestiona campañas y trabajo en el campo asignado");
    var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl6jEAAAAAASUVORK5CYII=");
    var observacion = new EventoInput { Tipo = "Plaga", Descripcion = "Presencia de insectos en hojas", FechaOcurrencia = DateTimeOffset.Now.AddDays(-4), Latitud = -33, Longitud = -57, Fotos = [new() { Base64 = Convert.ToBase64String(png), AutorCaptura = "Operario de prueba", FechaCaptura = DateTimeOffset.Now.AddDays(-4), Latitud = -33, Longitud = -57, OrigenDatos = "Captura de prueba declarada" }] };
    var eventoId = await servicio.GuardarEvento(operario, cicloTrabajo, null, observacion);
    Bien(await servicio.GuardarEvento(operario, cicloTrabajo, null, observacion) == eventoId, "Reenviar el mismo evento devuelve su Id sin duplicar fotos");
    var eventoGuardado = (await servicio.Cuaderno(admin, cicloTrabajo)).Eventos.Single();
    Bien(eventoGuardado.Fotos.Count == 1 && eventoGuardado.Autor == "operario@prueba.local", "La observación conserva autor del servidor y una sola foto");
    Bien((await servicio.Foto(tecnico, eventoGuardado.Fotos[0].Id)).Contenido.SequenceEqual(png), "La foto original se recupera byte por byte");
    await Rechaza(async () => { await servicio.Foto(otro, eventoGuardado.Fotos[0].Id); }, 404, "Las fotos no se leen desde otra empresa");
    observacion.Descripcion = "Otro dato con identificador ya usado";
    await Rechaza(async () => { await servicio.GuardarEvento(operario, cicloTrabajo, null, observacion); }, 409, "Un UUID no se reutiliza con datos diferentes");
    var archivoFalso = new EventoInput { Tipo = "Foto", Descripcion = "Archivo que debe rechazarse", FechaOcurrencia = DateTimeOffset.Now, Fotos = [new() { Base64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("<svg>contenido no aceptado</svg>")) }] };
    await Rechaza(async () => { await servicio.GuardarEvento(admin, cicloTrabajo, null, archivoFalso); }, 400, "No se almacenan SVG como fotos de campo");
    Bien((await servicio.Cuaderno(admin, cicloTrabajo)).Eventos.Count == 1, "Una foto inválida no deja una observación a medio guardar");
    var recienteChat = await servicio.ConsultarChat(operario, new("¿Qué observaciones te llegaron en estos minutos?"));
    Bien(recienteChat.Fuentes.Any(f => f.Ruta.EndsWith($"#observacion-{eventoId}")),
        "El chat reciente incluye una observación ocurrida días antes pero recibida ahora");
    await using (var db = factory.CreateDbContext())
    {
        var almacenado = await db.Eventos.FindAsync(eventoId);
        almacenado!.FechaRecepcionUtc = DateTime.UtcNow.AddMinutes(-20);
        await db.SaveChangesAsync();
    }
    var anteriorChat = await servicio.ConsultarChat(operario, new("¿Qué observaciones te llegaron recién?"));
    Bien(anteriorChat.Fuentes.All(f => !f.Ruta.EndsWith($"#observacion-{eventoId}")),
        "Una recepción de hace veinte minutos queda fuera de la ventana de quince minutos");
    await using (var db = factory.CreateDbContext())
    {
        var almacenado = await db.Eventos.FindAsync(eventoId);
        almacenado!.FechaRecepcionUtc = eventoGuardado.FechaRecepcionUtc;
        await db.SaveChangesAsync();
    }
    var plan = new TareaInput { Tipo = "Tratamiento", Descripcion = "Aplicar tratamiento indicado en hojas", Responsable = "Operario de prueba", AsignadoUsuarioId = "operario", EventoId = eventoId, FechaPrevista = hoy.AddDays(-3) };
    var tareaId = await servicio.GuardarTarea(tecnico, cicloTrabajo, null, plan);
    Bien(await servicio.GuardarTarea(tecnico, cicloTrabajo, null, plan) == tareaId, "Reenviar una tarea planificada no la duplica");
    await Rechaza(async () => { await servicio.GuardarTarea(operario, cicloTrabajo, null, new() { Tipo = "No permitido", Descripcion = "Plan sin autorización", Responsable = "Operario" }); }, 403, "El operario no indica intervenciones");
    var estadoTrabajo = (await servicio.Cuaderno(admin, cicloTrabajo)).Tareas.Single();
    await Rechaza(() => servicio.EstadoTarea(admin, tareaId, new(estadoTrabajo.Version, "Finalizada", "Intento sin ejecución")), 400, "Una tarea no finaliza sin jornadas activas");
    await Rechaza(async () => { await servicio.GuardarEvaluacion(tecnico, tareaId, null, new() { Observaciones = "Todavía no se ejecutó la tarea" }); }, 400, "No se confunde planificación con evaluación posterior");
    var jornada1 = new JornadaInput { VersionTarea = estadoTrabajo.Version, Fecha = hoy.AddDays(-3), Ejecutor = "Operario de prueba", TrabajoRealizado = "Primera mitad del trabajo indicado", Recursos = [new() { Nombre = "Producto de prueba", Cantidad = 2, Unidad = "L" }] };
    var jornadaId = await servicio.GuardarJornada(operario, tareaId, null, jornada1);
    Bien(await servicio.GuardarJornada(operario, tareaId, null, jornada1) == jornadaId, "Reintentar una jornada no duplica la ejecución");
    await Rechaza(async () => { await servicio.GuardarJornada(operario, tareaId, null, new() { VersionTarea = estadoTrabajo.Version, Fecha = hoy, Ejecutor = "Operario", TrabajoRealizado = "Intento con versión vieja" }); }, 409, "Una jornada pendiente con tarea modificada requiere revisión");
    estadoTrabajo = (await servicio.Cuaderno(admin, cicloTrabajo)).Tareas.Single();
    Bien(estadoTrabajo.Estado == "En curso" && estadoTrabajo.Evaluaciones.Count == 0, "Registrar una jornada no finaliza ni evalúa automáticamente la tarea");
    var jActual = estadoTrabajo.Jornadas.Single();
    var corregirJornada = new JornadaInput { Version = jActual.Version, VersionTarea = estadoTrabajo.Version, Fecha = jActual.Fecha, Ejecutor = jActual.Ejecutor, TrabajoRealizado = jActual.TrabajoRealizado, CostoTrabajo = 100, Moneda = "UYU", Recursos = [new() { Nombre = "Producto de prueba", Cantidad = 2, Unidad = "L", CostoUnitario = 25 }], Motivo = "Completar precios del trabajo realizado" };
    await servicio.GuardarJornada(admin, tareaId, jornadaId, corregirJornada);
    estadoTrabajo = (await servicio.Cuaderno(admin, cicloTrabajo)).Tareas.Single();
    var jornada2 = new JornadaInput { VersionTarea = estadoTrabajo.Version, Fecha = hoy.AddDays(-2), Ejecutor = "Operario de prueba", TrabajoRealizado = "Segunda jornada: completar la intervención", CostoTrabajo = 10, Moneda = "USD", Recursos = [new() { Clase = "Maquinaria", Nombre = "Equipo de prueba", Cantidad = 2, Unidad = "horas", CostoUnitario = 3 }] };
    await servicio.GuardarJornada(admin, tareaId, null, jornada2);
    var cuaderno = (await servicio.Cuaderno(tecnico, cicloTrabajo));
    estadoTrabajo = cuaderno.Tareas.Single();
    Bien(estadoTrabajo.Jornadas.Count == 2 && cuaderno.Costos.Single(c => c.Moneda == "UYU").Total == 150 && cuaderno.Costos.Single(c => c.Moneda == "USD").Total == 16, "Dos jornadas suman trabajo y recursos, separando monedas y sin duplicar totales");
    var vistaOperario = await servicio.Cuaderno(operario, cicloTrabajo);
    Bien(!vistaOperario.PuedeVerCostos && vistaOperario.Costos.Count == 0 && vistaOperario.Tareas.Single().Jornadas.All(j => j.Total is null && j.CostoTrabajo is null && j.Recursos.All(r => r.CostoUnitario is null)), "La API de operarios no incluye precios ni costos ocultos");
    Bien((await servicio.Cuaderno(contratista, cicloTrabajo)).Tareas.Count == 0, "Un contratista no ve tareas asignadas a otra persona");
    await Rechaza(async () => { await servicio.GuardarJornada(contratista, tareaId, null, jornada2); }, 404, "El contratista no registra jornadas ajenas");
    var campActual = (await servicio.Campanas(admin, otroPotrero)).Single();
    await Rechaza(() => servicio.CerrarCampana(admin, otroPotrero, cicloTrabajo, new() { Version = campActual.Version, FechaCierre = hoy, Resultado = "Otro", Motivo = "Cierre todavía no permitido" }), 400, "No se cierra una campaña con intervenciones pendientes");
    await servicio.EstadoTarea(tecnico, tareaId, new(estadoTrabajo.Version, "Finalizada", "Trabajo completo de ambas jornadas"));
    estadoTrabajo = (await servicio.Cuaderno(admin, cicloTrabajo)).Tareas.Single();
    Bien(estadoTrabajo.Estado == "Finalizada" && estadoTrabajo.Evaluaciones.Count == 0, "Una tarea finalizada puede estar pendiente de evaluación");
    await Rechaza(async () => { await servicio.GuardarEvaluacion(tecnico, tareaId, null, new() { Fecha = hoy.AddDays(-3), Observaciones = "Revisión anterior al final" }); }, 400, "La revisión no precede a la última ejecución");
    var evaluacionId = await servicio.GuardarEvaluacion(tecnico, tareaId, null, new()
    {
        Fecha = hoy.AddDays(-1),
        Resultado = "Parcial",
        Observaciones = "Disminuyó la presencia, persiste en algunas hojas"
    });
    var revision = (await servicio.Cuaderno(admin, cicloTrabajo)).Tareas.Single().Evaluaciones.Single();
    Bien(revision.DiasDesdeUltimaJornada == 1 && revision.Evaluador == "tecnico@prueba.local", "La evaluación conserva evaluador y días desde la última jornada");
    await Rechaza(() => servicio.EstadoTarea(tecnico, tareaId, new(estadoTrabajo.Version, "En curso", "Retomar sin invalidar revisión")), 400, "No se retoma trabajo con una evaluación vigente sin revisar esa evidencia");
    var externa = await servicio.GuardarTarea(admin, cicloTrabajo, null, new()
    {
        Tipo = "Laboreo externo",
        Descripcion = "Trabajo por empresa contratista",
        Responsable = "Empresa de prueba",
        Externa = true,
        AsignadoUsuarioId = "contratista"
    });
    Bien((await servicio.Cuaderno(contratista, cicloTrabajo)).Tareas.Single().Id == externa, "El contratista consulta exclusivamente su trabajo autorizado");
    var ext = (await servicio.Cuaderno(contratista, cicloTrabajo)).Tareas.Single();
    await servicio.GuardarJornada(contratista, externa, null, new()
    {
        VersionTarea = ext.Version,
        Fecha = hoy,
        Ejecutor = "Contratista identificado",
        TrabajoRealizado = "Trabajo externo realizado en el campo"
    });
    Bien((await servicio.Cuaderno(admin, cicloTrabajo)).Tareas.Single(t => t.Id == externa).Jornadas.Count == 1, "El contratista puede registrar su ejecución sin acceso a los costos");
    await servicio.EstadoEvento(admin, eventoId, new(eventoGuardado.Version, "Observación duplicada en la recorrida"));
    Bien((await servicio.Foto(admin, eventoGuardado.Fotos[0].Id)).Contenido.SequenceEqual(png), "Inactivar un evento conserva sus fotos originales");
    var geo = "{\"type\":\"Polygon\",\"coordinates\":[[[-57,-33],[-56.99,-33],[-56.99,-32.99],[-57,-33]]]}";
    var pMapa = await servicio.Potrero(admin, otroPotrero);
    await servicio.GuardarLimites(tecnico, otroPotrero, new(pMapa.Version, geo, "Delimitación inicial declarada"));
    Bien((await servicio.Potrero(admin, otroPotrero)).LimitesGeoJson == geo, "El límite geográfico se conserva como polígono real");
    await Rechaza(() => servicio.GuardarLimites(tecnico, otroPotrero, new(pMapa.Version, geo, "Corrección con versión antigua")), 409, "El mapa también controla modificaciones simultáneas");
    await using (var db = factory.CreateDbContext())
    {
        Bien(await db.Recursos.CountAsync(r => r.JornadaId == jornadaId) == 2, "Rectificar recursos no elimina sus registros anteriores");
        Bien(await db.Fotografias.CountAsync(f => f.EventoId == eventoId) == 1, "Reintentos no duplican evidencia fotográfica");
    }

    RespaldoLocal.Crear(archivo, respaldo);
    Bien(RespaldoLocal.Verificar(respaldo) == 1, "Un respaldo recuperado mantiene base íntegra y bytes de la fotografía original");
    Console.WriteLine($"\n{comprobaciones} comprobaciones correctas.");
}
finally
{
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    if (File.Exists(archivo))
        File.Delete(archivo);
    if (File.Exists(respaldo))
        File.Delete(respaldo);
}
