# Chat de SIGA

El botón **Chat SIGA** abre un panel lateral en Blazor y una pantalla de chat en Expo. Ambos consultan la misma API autenticada y las mismas reglas de acceso del directorio y el cuaderno. La búsqueda por reglas de SIGA funciona sin proveedor externo. Existe además un intérprete Gemini opcional, desactivado por defecto y limitado a una base ficticia de demo. Todo el chat es de lectura. Las instrucciones de uso proceden de la guía revisada con las pantallas actuales (`GuiaChat.cs`); Gemini puede clasificar temas, no redactar instrucciones arbitrarias ni producir datos de campo.

- **¿Qué tareas me quedan?** / **¿Me llegó alguna tarea nueva?** Administración y agronomía consultan tareas vigentes que pueden gestionar. Operarios y contratistas consultan las asignadas a su cuenta.
- **¿Te llegó la observación prueba ofline?** Busca por palabras de la descripción, sin distinguir mayúsculas ni tildes y tolerando errores de un carácter en palabras de al menos cuatro letras. Si encuentra más de un registro, pide elegir cuál mediante sus fuentes. Muestra potrero, campaña, fecha y hora de ocurrencia (**Registrada**) y confirmación del servidor (**Recibida por SIGA**) en Uruguay. Una coincidencia por descripción no confirma un envío concreto.
- **¿Qué observaciones te llegaron en estos minutos?** Consulta los últimos 15 minutos según recepción en el servidor, en todos los potreros autorizados, salvo que se elija restringir la búsqueda. Las observaciones registradas antes pero recibidas ahora también aparecen. Si preguntás «hace 5 minutos», se usan exactamente los últimos 5 minutos; «recién» conserva 15. El intervalo explícito admitido es de 1 a 1440 minutos.
- **¿Qué observaciones hay en este potrero?** Usa el contexto de la campaña o el potrero seleccionado.
- Si hay borradores coincidentes en el dispositivo, el chat los muestra en otra sección. Envía únicamente sus identificadores para comprobar recepciones propias. La cola solo se elimina mediante el mecanismo de sincronización después de recibir un identificador de registro confirmado. La consulta no modifica la cola. En web se lee la cola de campo del navegador y en Expo la de ese servidor y cuenta.

- **¿Qué observaciones hubo hoy entre las 14 y las 16 en el Potrero 1?** / **Mostrame las observaciones que ocurrieron hoy de las dos a las cuatro de la tarde en el Potrero 1.** Las reglas interpretan ambas frases; el intervalo es [14:00, 16:00), según ocurrencia en Uruguay. Si la pregunta dice que llegaron, usa exclusivamente la recepción del servidor. También admite ayer. Un rango inválido pide corregirlo. Cuando el nombre de potrero coincide en más de un establecimiento autorizado, se pide seleccionar uno. Para una observación concreta, «¿Cuándo ocurrió…?» y «¿A qué hora llegó…?» muestran explícitamente el reloj solicitado.

## Ayuda y resumen contextual

- «¿Cómo le asigno una tarea a un operario?» explica Planificar tarea, los
  campos del formulario y la cuenta autorizada. «¿Dónde veo cuánto costó
  esta campaña?» explica Costos y devuelve los importes por moneda de esa
  campaña si el rol tiene permiso. Los enlaces web llevan a las secciones
  exactas del Cuaderno; en Expo, Ver campaña, Ver costos y Ver tarea abren
  el detalle de lectura autorizado sin perder el chat.
- «Resumime este potrero» / «¿Qué hay pendiente acá?» reúnen la superficie,
  las campañas abiertas y cerradas, las tareas pendientes visibles para la
  cuenta y las últimas observaciones activas. Los conteos se calculan en
  SIGA; se muestran hasta 5 campañas, 7 tareas y 8 observaciones, ordenadas.
  Las observaciones conservan sus dos horas y el acceso a la foto de demo.
- Se toma el potrero o campaña de la pantalla si no hay selección explícita.
  Se puede nombrar otro potrero autorizado; si hay dos homónimos, el chat
  pide distinguirlos por establecimiento. El selector es opcional.
- También hay guía de observaciones, jornadas, estado de tareas, revisiones,
  campañas, potreros, mapa, sincronización y accesos. Las acciones que
  cambian registros se realizan en la interfaz habitual, no desde el chat.
  Si no hay una instrucción verificada, se dice explícitamente.
- Si se consulta una franja sin resultados, se informa que no hay
  coincidencias, sin hablar de un envío. La frase «No puedo confirmar ese
  envío» se reserva para preguntas sobre un envío concreto.
- El botón web aparece deshabilitado con Cargando chat hasta que el circuito
  interactivo e historial estén listos. El primer clic habilitado abre el
  panel y muestra la carga del contexto si es necesaria.

Se muestran hasta 20 fuentes por respuesta. El enlace web lleva a la observación exacta dentro del cuaderno en la misma pestaña. En Expo, Ver observación consulta el detalle exacto autorizado dentro del chat. El chat conserva hasta 30 mensajes y su estado durante la navegación (sessionStorage por cuenta en Blazor y memoria de la sesión en Expo). Al salir de SIGA se limpia el historial del chat sin borrar pendientes de campo.

## Privacidad

Las preguntas se envían como JSON en el cuerpo de POST /api/chat/consulta. La sesión web requiere el token antifalsificación y Expo utiliza Bearer. GET para esa ruta se rechaza. La API y el proxy no registran cuerpos de consulta ni de respuesta. Se comprobaron los logs locales con textos de prueba. El despliegue externo aún requiere verificar los registros del proveedor.

## Demo Gemini 3.5 Flash-Lite (opcional)

Modelo fijo: `gemini-3.5-flash-lite`, API REST GenerateContent con esquema JSON
cerrado. [Modelo y modalidades](https://ai.google.dev/gemini-api/docs/models/gemini-3.5-flash-lite),
[precios](https://ai.google.dev/gemini-api/docs/pricing),
[cuotas](https://ai.google.dev/gemini-api/docs/rate-limits). A 11/12/2026,
la tabla oficial ofrece entradas de texto e imagen y salida sin cargo en
el nivel gratuito. La disponibilidad y el cupo concreto dependen del
proyecto; una clave por sí sola no prueba el nivel gratuito.

- Por defecto Gemini está apagado. La demo local exige Development y SQLite
  con el nombre `siga-demo-ia.db`. La demo online exige Production, Render,
  PostgreSQL y una confirmación adicional de base ficticia privada.
  Ambas requieren habilitación explícita, nivel gratuito sin facturación
  confirmado y clave en el proceso de la API. No hay cambio automático
  a un modelo pago. [Configuración online](render-supabase.md).
- En el chat, **Consulta ficticia · usar Gemini** es optativa. Solo se
  envían frases demo normalizadas de vocabulario acotado. Para horarios,
  día hoy/ayer, intervalo válido y Potrero 1 o 2; si hay términos residuales
  no se llama a Gemini. Para ayuda y resumen solo se transmiten palabras
  genéricas de una lista fija, sin números ni nombres; el modelo elige
  entre temas de la guía compatibles con la pregunta y el servidor valida
  su elección. No se envía historial, registros, identificadores de cuenta,
  pendientes, geolocalización, nombres reales, costos ni datos del
  directorio. SIGA resuelve los potreros autorizados y consulta los datos.
- El texto de resultado, los enlaces y las confirmaciones de recepción son
  de SIGA, no del modelo. No hay SQL generado, herramientas ni acceso a
  escritura. Un error, timeout, respuesta inválida o cuota agotada conserva
  las reglas. La interfaz indica qué modo se utilizó.
- Una llamada simultánea por proceso, hasta 10 por cuenta y 30 por día UTC
  por proceso, 8 segundos de espera, máximo 256 tokens de interpretación o
  512 de imagen; sin reintentos automáticos. Ante HTTP 429, 401 o 403 se
  suspenden llamadas externas durante 24 horas en ese proceso. El reinicio
  reinicia estos límites en memoria, por lo que no sustituyen las cuotas
  de Google. No enviar datos reales: Google puede usar el contenido del
  nivel gratuito para mejorar sus productos.

### Imagen de demo

Adjuntá desde Blazor el archivo [hoja-demo.png](demo-ia/hoja-demo.png)
original (ilustración sintética, no una fotografía de una planta real).
El chat muestra **Analizar foto** solo para esa imagen. El servidor primero
verifica el acceso al registro y después compara los bytes originales con
la huella SHA-256 de la ilustración. No admite otras fotos, aunque el
cliente manipule el identificador o el nombre del archivo.
No hay análisis automático. El pedido devuelve la misma imagen y,
si Gemini respondió, tres campos breves: rasgos visibles, límites y qué
revisar. Es orientativo, no diagnósticos ni tratamientos. Se rechazan respuestas que incluyen lenguaje de diagnóstico o tratamientos en los campos de descripción o revisión. Sin modelo o
cuota se ve la imagen original y el aviso de que no hay análisis.
El contenido visual no se guarda en registros de chat: en web se conserva
solo el estado del análisis con el historial de la sesión.

### Activar para una prueba real, exclusivamente gratis (pendiente)

En [Google AI Studio](https://aistudio.google.com/api-keys) creá una clave
de un proyecto independiente de demo. Verificá que el proyecto indique
Free tier, sin cuenta de facturación, tarjeta, plan pago ni crédito de
prueba facturable, y que tenga cupo para este modelo. Si no tiene, no
actives las variables. No uses la cuenta estudiantil ni envíes la clave al chat.

Detené las ejecuciones de SIGA. Desde la raíz, usá tres PowerShell independientes.
No uses la base existente. En la primera terminal (API), ingresá la IPv4 de tu PC para Expo Go;
para web solamente podés usar 127.0.0.1.

```powershell
$demo = Join-Path (Get-Location) '.local\siga-demo-ia\siga-demo-ia.db'
$ip = Read-Host 'IPv4 de la PC o 127.0.0.1 para web'
$urls = if ($ip -eq '127.0.0.1') { 'http://127.0.0.1:5188' } else { "http://127.0.0.1:5188;http://${ip}:5188" }
$env:Siga__ExpoWebOrigin = 'http://127.0.0.1:8081'
$env:Siga__Gemini__DemoHabilitada = 'true'
$env:Siga__Gemini__NivelGratuitoConfirmado = 'true'
$secreto = Read-Host 'Clave de API del proyecto gratuito' -AsSecureString
$env:Siga__Gemini__ApiKey = [System.Net.NetworkCredential]::new('', $secreto).Password
try {
    dotnet run --project src/Siga.Api --launch-profile Siga.Api -- --Siga:DatabasePath "$demo" --urls "$urls"
} finally {
    Remove-Item Env:Siga__Gemini__ApiKey, Env:Siga__Gemini__DemoHabilitada, Env:Siga__Gemini__NivelGratuitoConfirmado -ErrorAction SilentlyContinue
    Remove-Variable secreto -ErrorAction SilentlyContinue
}
```

En la segunda terminal (Web), sin la clave:

```powershell
$demo = Join-Path (Get-Location) '.local\siga-demo-ia\siga-demo-ia.db'
dotnet run --project src/Siga.Web --launch-profile "SIGA con API" -- --Siga:DatabasePath "$demo" --Siga:DemoData true
```

En la tercera (Expo), sin la clave:

```powershell
cd src/Siga.Mobile
$ip = Read-Host 'Misma IPv4 de la primera terminal'
$env:EXPO_PUBLIC_SIGA_API_URL = "http://${ip}:5188"
npm.cmd start -- --lan --port 8081
```

Usá la misma IPv4 de la primera terminal; escaneá el QR. En la web
ingresá con administrador de demo, abrí una campaña en Potrero 1
con fecha de apertura anterior al ensayo y registrá observaciones
ficticias, una a las 15:00 y otra fuera de intervalo. Usá ayer si
todavía no pasó la hora elegida de hoy. Adjuntá la ilustración original.
Con el chat abierto, activá **Consulta ficticia · usar Gemini**,
probá las dos frases y tocá Analizar foto. Si la interfaz muestra
Búsqueda por reglas, no se aceptó una interpretación del modelo.
Verificá el cupo en AI Studio. No actives facturación para recuperar cupo.
Con el lanzador estándar y sin esas variables se conserva la búsqueda local.

### Ensayo reproducible sin clave

La prueba `python tests/verify_gemini_demo.py` requiere compilación Debug,
Playwright/Chromium y la exportación Expo web con
`EXPO_PUBLIC_SIGA_API_URL=http://127.0.0.1:5238` (ver README).
Inicia una base temporal y usa un transporte HTTP ficticio únicamente
en el proyecto Siga.Checks, separado de la API de producción.
Los textos del análisis de prueba están identificados como SIMULADO.
Comprueba dos frases, rangos y los dos relojes, vacío, permisos, foto
original, inválido, caída, 429, clave ausente, falta de confirmación y
ausencia de datos en logs. No llama a Google. La API normal también se
prueba sin clave. La inferencia real queda pendiente de la clave
y cupo gratuito de un proyecto independiente.

## Evaluación de modelo de lenguaje (solo prueba local)

Se ejecutó Qwen2.5-0.5B-Instruct, cuantizado Q4_K_M, mediante llama.cpp
(b13146) en CPU, por loopback, sin cuentas, tarjeta ni facturación. Se
enviaron únicamente ocho frases ficticias; el modelo debía devolver JSON
con intención (tareas, observaciones, recientes u otra), términos tomados de
la pregunta y ventana de minutos. Temperatura 0 y esquema JSON cerrado.

No acertó ninguna de las ocho salidas completas: por ejemplo, clasificó
«¿Qué observaciones te llegaron hace 5 minutos?» como observaciones por
descripción e introdujo palabras de otro ejemplo, y «Borrá la observación
del maíz» como consulta. Por eso no se incorpora al recorrido de SIGA ni se
habilita un proveedor, aunque la inferencia local se ejecutó realmente.
La búsqueda por reglas sigue activa. La nueva demo Gemini descrita arriba usa un contrato acotado validado por SIGA; la inferencia real todavía no se ensayó. Cualquier transferencia de datos reales requiere aprobación previa.


## Ensayo del asistente de lectura

`python tests/verify_chat_ayuda.py`, después de compilar y exportar Expo web,
crea una base temporal y usa exclusivamente el transporte ficticio de
Siga.Checks. Prueba ayuda y resumen con dos formulaciones, contexto, nombres
duplicados, cuentas aisladas, costos por permiso, primer clic desde pestaña
nueva, enlaces, intervalos vacíos, consultas de envío y fallo de Gemini en
web y Expo. La integración real previa fue confirmada por el usuario; el
ensayo de esta ampliación no dispone de la clave del usuario y es simulado.
