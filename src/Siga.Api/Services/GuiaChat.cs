using System.Text.RegularExpressions;

namespace Siga.Web.Services;

public static class GuiaChat
{
    public const string Resumen = "resumen";
    public const string Asignar = "asignar";
    public const string Costos = "costos";
    public const string Observar = "observar";
    public const string Jornada = "jornada";
    public const string Campanas = "campanas";
    public const string Sincronizar = "sincronizar";
    public const string Mapa = "mapa";
    public const string Accesos = "accesos";
    public const string Foto = "foto";
    public const string Tareas = "mis_tareas";
    public const string EstadoTarea = "estado_tarea";
    public const string Evaluacion = "evaluacion";
    public const string Potreros = "potreros";
    public const string Uso = "uso";

    private static readonly Dictionary<string, string> Pasos = new()
    {
        [Asignar] = "En la web: 1) Entrá a tu empresa, establecimiento y potrero; abrí sus campañas. 2) Abrí el Cuaderno de una campaña abierta y tocá Planificar tarea. 3) Completá tipo de trabajo, fecha prevista, instrucciones y responsable. 4) En Cuenta que podrá registrar las jornadas, elegí al operario habilitado para ese establecimiento. 5) Tocá Guardar tarea. La asignación aparecerá en Mis tareas de su móvil cuando consulte SIGA. Administración y agronomía pueden planificar; el operario registra sus jornadas.",
        [Costos] = "En la web: entrá al potrero, abrí sus campañas y el Cuaderno de la campaña que quieras consultar. Debajo del resumen, tocá Costos. Allí están los totales de jornadas activas separados por moneda, sin conversiones. También podés entrar desde la empresa a Problemas, resultados y costos y filtrar por establecimiento, potrero y campaña. Solo administración y agronomía tienen permiso de costos.",
        [Observar] = "En la web: abrí el Cuaderno de una campaña abierta y tocá Registrar observación. Completá tipo, descripción y fecha; podés adjuntar fotos y ubicación. En Expo: prepará la campaña, entrá a Trabajo de campo, completá la observación, la foto y la ubicación, y guardala. Sin conexión queda en la cola del dispositivo.",
        [Jornada] = "En Expo: desde Inicio, abrí Mis tareas y tocá Ver tarea. Completá fecha de ejecución y Trabajo realizado; guardá la jornada. En la web: entrá al Cuaderno, Tareas y jornadas, y usá Registrar jornada en la tarea autorizada. Registrar una jornada no finaliza la tarea automáticamente.",
        [Campanas] = "En la web: elegí empresa, establecimiento y potrero; tocá Recorrer sus campañas. Administración o agronomía pueden usar Abrir campaña, completar nombre, cultivo y fecha de apertura, y confirmar. Desde allí podés abrir el Cuaderno. Para cerrar, entrá a la campaña abierta, usá Registrar cierre, completá fecha, resultado, producción si corresponde y motivo; confirmá el cierre. Una campaña cerrada permanece como historial y esta versión no permite reabrirla.",
        [Sincronizar] = "La app de Expo y la pantalla Campo guardan los pendientes localmente si la API no responde. Mientras estén abiertas, reintentan cuando vuelve la conexión; Reintentar ahora es el respaldo manual. Solo se marca enviado con confirmación de SIGA. Si cambió o se canceló la tarea, revisá el pendiente y su estado antes de reenviar.",
        [Mapa] = "En la web: usá Mapa en la barra superior. Elegí el establecimiento y el potrero. Administración puede establecer o editar el punto del potrero. Las observaciones con ubicación también aparecen en el mapa. El mapa no sustituye el Cuaderno.",
        [Accesos] = "En la web: desde la empresa, entrá a Administrar personas y accesos. El administrador puede habilitar la cuenta, elegir su rol y asignarle establecimientos. Después aparece entre las cuentas autorizadas para tareas cuando corresponda. Los permisos no se cambian desde el chat.",
        [Foto] = "Buscá una observación guardada que tenga la imagen ficticia de demo y tocá Analizar foto. SIGA verifica el acceso y muestra el original. Si Gemini está habilitado, devuelve rasgos visibles, límites y qué revisar; no da diagnósticos ni tratamientos. Las fotos reales no se envían al proveedor.",
        [Tareas] = "En Expo: tocá Tareas en Inicio para abrir Mis tareas. Allí aparecen las tareas abiertas asignadas a tu cuenta; Ver tarea abre sus instrucciones. El aviso de asignación también permite abrirla. Marcar como leído no elimina la tarea.",
        [EstadoTarea] = "En la web, administración o agronomía abren el Cuaderno de la campaña, Tareas y jornadas, y el detalle de la tarea. Desplegá Cambiar estado, elegí el estado correspondiente, completá el motivo y tocá Confirmar estado. Para finalizar debe existir una jornada registrada. No se cambia el estado desde el chat.",
        [Evaluacion] = "En la web, administración o agronomía abren Tareas y jornadas en el Cuaderno. En una tarea finalizada, en Revisiones posteriores tocá Revisar resultado. Completá fecha, resultado y observaciones; usá Guardar evaluación. Una evaluación registra el resultado observado, no demuestra su causa.",
        [Potreros] = "En la web, administración puede abrir la empresa y el establecimiento correspondiente, tocar Nuevo potrero, completar nombre, superficie y referencia de límites, y Guardar potrero. La ubicación del punto se establece después desde Mapa. La edición requiere los permisos de administración.",
        [Uso] = "Soy el asistente de lectura de SIGA. Puedo explicar cómo usar el Cuaderno, planificar tareas, registrar observaciones y jornadas, consultar campañas, costos y pendientes, y resumir un potrero. No modifico registros. Probá preguntarme cómo asignar una tarea o pedime un resumen de este potrero."
    };

    public static string Explicar(string tema) => Pasos.GetValueOrDefault(tema) ??
        "No tengo una instrucción verificada para esa pregunta de SIGA. Podés consultar las campañas, tareas, observaciones, costos, mapa o sincronización.";

    private static bool Hay(string texto, string patron) => Regex.IsMatch(texto, patron);

    public static bool EsAyuda(string texto) => Hay(texto,
        @"\b(?:como|donde|pasos?|ayuda|explic\w*|ensena\w*|dame instrucciones|procedimiento|forma de|manera de|me indicas|indicame|orientame|que boton|en que pantalla|que hago para|que tengo que hacer|que debo hacer|de que manera|puedo ver|puedo registrar|puedo asignar)\b");

    public static bool EsCambio(string texto) => Hay(texto,
        @"^(?:por favor\s+)?(?:borra\w*|elimina\w*|crea\w*|asigna\w*|cambia\w*|modifica\w*|cierra\w*|inactiva\w*)\b");

    public static List<string> Temas(string texto)
    {
        if (!EsAyuda(texto) && Hay(texto, @"\bobservaciones?\b") &&
            Hay(texto, @"\b(?:hoy|ayer|entre|lleg\w*|recib\w*|envio|buscar|busca|hace)\b") &&
            !Hay(texto, @"\b(?:resum\w*|panorama)\b"))
            return [];

        var potrero = Hay(texto, @"\b(?:potreros?|campo|aca|aqui)\b");
        var resumen = Hay(texto, @"\b(?:resum\w*|panorama|balance|situacion|informacion|info|informe|repaso|vision general|estado general|como va|todo lo que|que tenemos|que hay pendiente|que queda por hacer|que falta hacer)\b");
        var consultaObservaciones = Hay(texto, @"\bobservaciones?\b") && !Hay(texto, @"\b(?:resum\w*|panorama|informacion|info)\b");

        if ((resumen && (potrero || Hay(texto, @"\b(?:resum\w*|que hay pendiente|que queda por hacer)\b"))) ||
            (potrero && !consultaObservaciones && Hay(texto, @"\bpendient\w*\b") && !EsAyuda(texto)))
            return [Resumen];

        var ayuda = EsAyuda(texto);
        var temas = new List<string>();

        if (Hay(texto, @"\b(?:cost\w*|gast\w*|importe\w*|cuanto pag\w*|precio\w*|total de gastos)\b") &&
            (ayuda || Hay(texto, @"\b(?:campana|total|cuanto|campanas)\b")))
            return [Costos];
        if (ayuda)
        {
            if (Hay(texto, @"\b(?:asign\w*|planific\w*|encarg\w*|encomend\w*|deleg\w*|design\w*|indic\w*|pon\w*|darle|mandar|crear|crear una|nueva)\b") &&
                Hay(texto, @"\b(?:tarea\w*|trabajo\w*|operario\w*)\b"))
                return [Asignar];
            if (Hay(texto, @"\btareas?\b") && Hay(texto, @"\b(?:estado|finaliz\w*|cancel\w*|complet\w*)\b"))
                temas.Add(EstadoTarea);
            if (Hay(texto, @"\b(?:evalu\w*|revisar resultado|revision posterior)\b"))
                temas.Add(Evaluacion);
            if (Hay(texto, @"\bpotreros?\b") && Hay(texto, @"\b(?:crea\w*|nuev\w*|edit\w*|alta|guardar)\b"))
                temas.Add(Potreros);
            if (Hay(texto, @"\b(?:analiz\w*|interpret\w*|ver|analisis)\b") && Hay(texto, @"\b(?:foto\w*|imagen\w*)\b"))
                temas.Add(Foto);
            if (Hay(texto, @"\b(?:jornada\w*|ejecucion|trabajo realizado)\b"))
                temas.Add(Jornada);
            if (Hay(texto, @"\b(?:observacion\w*|anot\w*|registrar un problema)\b"))
                temas.Add(Observar);
            if (Hay(texto, @"\b(?:sincron\w*|offline|pendientes de campo|sin conexion|sin internet|reenvi\w*)\b"))
                temas.Add(Sincronizar);
            if (Hay(texto, @"\b(?:mapa|ubic\w*|georreferenci\w*|coordenada\w*)\b"))
                temas.Add(Mapa);
            if (Hay(texto, @"\b(?:usuario\w*|cuentas?|permisos?|accesos?|roles?)\b"))
                temas.Add(Accesos);
            if (Hay(texto, @"\b(?:mis tareas|tareas asignadas|tareas que me|aviso\w*|ver tareas|veo las tareas)\b"))
                temas.Add(Tareas);
            if (Hay(texto, @"\b(?:campana\w*|cultivo\w*|ciclo\w*)\b") &&
                Hay(texto, @"\b(?:abr\w*|crea\w*|inicia\w*|cierra\w*|cerr\w*|reabr\w*|ver|veo|consulta\w*|buscar|nueva)\b"))
                temas.Add(Campanas);
        }

        if (temas.Count == 0 && Hay(texto, @"^[\s¿¡]*(?:hola|buenas|buen dia|buenas tardes|buenas noches|como andas|como estas|que podes hacer|que sabes hacer|como funciona siga|que es siga|ayuda)[\s¿?¡!.]*$"))
            temas.Add(Uso);

        return temas;
    }

    public static List<string> TemasPosibles(string texto)
    {
        var posibles = new List<string>();

        if (Hay(texto, @"\b(?:tareas?|trabajos?|operarios?)\b"))
            posibles.AddRange([Asignar, Jornada, Tareas, EstadoTarea, Evaluacion]);
        if (Hay(texto, @"\b(?:campanas?|cultivos?|ciclos?)\b"))
            posibles.AddRange([Campanas, Costos, Observar, Asignar]);
        if (Hay(texto, @"\b(?:potreros?|establecimientos?)\b"))
            posibles.AddRange([Potreros, Mapa, Resumen, Campanas]);
        if (Hay(texto, @"\b(?:observaciones?|fotos?|imagenes?)\b"))
            posibles.AddRange([Observar, Foto]);
        if (Hay(texto, @"\b(?:usuarios?|cuentas?|permisos?|accesos?)\b"))
            posibles.Add(Accesos);

        return posibles.Distinct().ToList();
    }
}
