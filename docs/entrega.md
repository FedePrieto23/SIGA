# SIGA — Control de entrega

Usá datos ficticios y registrá el commit exacto del ensayo. La instalación limpia con Blazor, API separada, SQLite y Expo web se verificó en Linux. La ubicación de potreros se probó con Chromium. El equipo confirmó en Windows que **+ Nuevo potrero** aparece y funciona con la cuenta administradora y que el potrero permanece después de reiniciar SIGA. Quedan pendientes la repetición del mapa en Windows y parte del recorrido con iPhone físico.

## Ajustes previos al hosting (12/12/2026)

El equipo confirmó en la laptop de defensa y en el iPhone físico la recepción
de tareas, el guardado de una jornada, la vuelta de la observación offline con
foto y ubicación y una respuesta real de Gemini en web. Son pruebas
informadas por el equipo, anteriores a los ajustes de esta tanda.

- La edición de ficha reproducida en Chromium insertaba el formulario por
  encima de la zona visible incluso con WebSocket conectado. Retener la
  negociación de Blazor también reveló un botón activo durante el prerender
  que no respondía al clic. La conexión observada en la laptop no basta para
  atribuirle el error. Ahora las acciones esperan el componente interactivo y
  el formulario recibe el foco. Se probó el primer clic, Atrás, la vista
  lista, una desconexión/reconexión controlada, el guardado y recarga,
  auditoría, geometría intacta y el rechazo de edición al técnico y operario.
- Las observaciones muestran descripción, estado, horarios uruguayos, mapa y
  fotos ampliables. Los metadatos originales se pueden consultar en
  **Ver detalles**; allí la recepción local se distingue de la UTC.
  Se verificaron los bytes de la imagen, las coordenadas y los autores,
  y que consultar la tarjeta no altera sus registros.
- El chat pliega filtros y atajos por defecto, muestra el estado de Gemini
  en una línea y conserva la entrada abajo. El historial ocupó aproximadamente
  64% a 1280 × 520, 69% a 1366 × 600 y 58% a 390 × 460, con reglas y varias
  respuestas. Se comprobó el desplazamiento del historial, recarga y acceso
  a las opciones. Pasaron también las pruebas del Cuaderno y de ayuda y
  resumen, además de la regresión Gemini con transporte simulado (estado
  activo visible, enlaces, historial y respaldo por reglas). No se enviaron
  datos ni llamadas reales a Google en esta tanda.

Compilación sin advertencias ni errores; 89 comprobaciones de negocio,
158 HTTP locales y 159 con API separada. Se exportó Expo web para las
pruebas de navegador.

Para repetir en la laptop: ejecutar el lanzador del README, editar y guardar
una ficha desde el establecimiento, abrir los detalles y ampliar una foto
del Cuaderno, y hacer varias consultas al chat con Filtros y atajos plegados.
El ZIP anterior se mantiene; esta revisión es otro paquete local. No se
modifica ni publica el hosting.


## Cierre de la entrega local (11/12/2026)

La versión parte de `4cdaede` y solo cambia la presentación de las fechas
del Cuaderno, la prueba de esa presentación y la documentación de entrega.
Registro de tarea, fecha prevista, ocurrencia y recepción de observación,
ejecución y recepción de jornada se muestran con rótulos separados y
tipografía de cuerpo. Las conversiones a Uruguay y los valores no cambian.

Comprobaciones en Linux desde una copia extraída de los archivos versionados,
sin base ni dependencias instaladas:

- Restauración de NuGet y compilación de la solución con .NET SDK 10.0.100:
  0 advertencias y 0 errores; 89 comprobaciones de negocio y 158 HTTP en modo
  local / 159 con API separada.
- El Cuaderno en Chromium comprobó las fechas contra los datos de la API,
  incluidos un registro que cruza la medianoche UTC, las fichas a 390 px
  de ancho, pestañas, filtros, fotos, enlace al mapa, permisos, costos y enlaces del
  chat que conservan el historial.
- Instalación con `npm ci` y exportación Expo para web, Android e iOS.
  Inicio separado de API, Web y Expo Metro con los puertos 5188, 5186 y 8081,
  los perfiles locales y una base de demo nueva; ingreso como administrador y
  visualización de la misma empresa en Blazor y Expo web, sin clave Gemini.

No se ejecutó el lanzador Windows en la laptop ni se escaneó el QR desde
un iPhone en esta tanda. Son ensayos físicos posteriores, no requisitos
de construcción del ZIP. El equipo ya confirmó Gemini en su demo real;
en este cierre no hubo llamadas al proveedor, ni cambios de IA o hosting.
El archivo de entrega se genera solo desde el árbol Git, sin bases, claves
privadas, archivos personales ni dependencias generadas. Las dudas de
alcance se mantienen en el documento del obligatorio.


## Estado frente a la consigna

| Pedido | Función y evidencia | Pendiente |
| --- | --- | --- |
| Gestionar el territorio y controlar accesos | Blazor permite administrar establecimientos, potreros, campañas y usuarios. Expo consultó un potrero creado desde Blazor. | Repetir el recorrido en Windows con las cuentas de demo. |
| Ubicar establecimientos y potreros en el mapa | En Chromium se creó un potrero sin coordenadas, se eligió un punto, se recargó y se centró el mapa. Mover y cancelar conservaron el polígono y el punto del establecimiento. Técnico y operario reciben HTTP 403 al intentar cambiar el punto. | Repetir los clics y la recarga con el navegador de Windows. |
| Guardar observaciones y evidencias sin red | En Expo web se guardó una foto con coordenadas simuladas mientras la API estaba apagada. Tras recargar, el pendiente conservó la foto y la ubicación. Al restaurar la API en la misma URL, Blazor mostró un solo registro. | En iPhone ya se comprobó un envío con cámara y GPS en línea y un guardado sin conexión. Falta confirmar la sincronización al reconectar y revisar la miniatura. |
| Registrar trabajo offline y sincronizar sin duplicados | Desde Blazor se asignaron tareas al operario de demo. En Expo web se guardaron jornadas sin acceso a la API. Una se sincronizó al reconectar y otra se revisó al cambiar la tarea. Cada una quedó registrada una vez. La jornada de la tarea cancelada quedó disponible para revisar. | Repetir en iPhone y confirmar el alcance de creación de tareas nuevas desde el móvil. |
| Consultar historial, intervenciones, resultados y costos | El cuaderno, el historial y los informes están implementados y cubiertos por comprobaciones de negocio y HTTP. | En la defensa, mostrar una observación con foto, la tarea asociada, su resultado y el costo desde un perfil autorizado. |

## Validación del motivo

En la versión `b5059b7`, Chromium reprodujo el mensaje «Explicá el motivo del cambio en entre 5 y 300 caracteres» al editar un potrero sin motivo y al guardar un límite con solo espacios. La API devolvió HTTP 400 con el mensaje y conservó los datos. Crear el potrero y establecer o mover su punto de referencia funcionaron sin pedir motivo.

La edición de ficha y el guardado de límites ahora muestran el error al lado del motivo, antes de enviar. Conservan el texto, los datos de la ficha o el polígono en edición para poder corregirlos y guardar desde la misma pantalla. El servidor conserva sus validaciones y la auditoría de los cambios válidos. En Chromium se probaron motivo vacío, solo espacios, 4, 5, 300 y 301 caracteres en ambos flujos. Los inválidos quedaron en el formulario sin enviar cambios. Las pruebas HTTP confirmaron que tampoco se guardan ni generan auditoría si se envían directamente a la API. Pasaron 84 comprobaciones de negocio, 135 HTTP con API separada y 134 en modo local.

## Sincronización de campo en Expo web

El guardado local ya sobrevivía a una recarga. En la versión `f216917`, se reprodujo que un estado de red atrasado podía bloquear el reintento manual aun con la API disponible. Ahora el estado de red avisa cuándo intentar y la API determina si se puede enviar. También se simuló una respuesta incompleta después de que el servidor aceptara la observación. Al reabrir Expo y reenviar, el mismo identificador confirmó el registro existente. En Blazor quedó una sola observación con foto y ubicación, y la cola se vació.

En Chromium se verificó que la miniatura del borrador cargara tras recargar y que el JPEG se pudiera abrir desde Blazor. La vista del pendiente ahora indica si la foto está guardada y si falla la vista previa. La miniatura observada en Expo Go queda pendiente de repetir en el dispositivo. También se comprobó que, al actualizar empresas o potreros, se conserven la lista, los controles y su posición y aparezca el resultado de la consulta.

Se repitieron la compilación .NET, la exportación de Expo para web, Android e iOS y las comprobaciones de negocio y HTTP indicadas arriba. El arranque de los tres proyectos del README se comprobó en Linux con una base nueva.

## Jornada abierta y demo compartida

En Expo web, **Actualizar tareas** mostró las indicaciones nuevas sin borrar el texto de la jornada. Se guardó con la versión actual mientras la API era inaccesible. Se simuló la pérdida de la respuesta tras aceptar el envío. Al reabrir, la cola se vació y Blazor mostró una sola jornada. Se verificaron también los avisos y el guardado deshabilitado con una tarea cancelada y otra reasignada. En esta tanda pasaron 84 comprobaciones de negocio, 137 HTTP con API separada y 136 HTTP en modo local.

La [demo HTTPS](demo-compartida.md) se ensayó en Linux con dos cuentas y dos orígenes de loopback. Ambas consultaron el potrero y la foto en el mismo host. Reiniciar Web y API conservó el registro y los bytes de la foto. Se verificó el respaldo y se extrajo la base para comprobar su integridad y el potrero restaurado. La prueba desde dos redes reales queda pendiente.

## Arranque, fecha operativa y avisos

- `Iniciar-SIGA.ps1` usa la ruta de demo `.local/siga-demo-movil/siga.db`. En PowerShell 7 sobre Linux se comprobó su sintaxis y, con funciones de red simuladas, elección de IPv4, orden API → Web → Expo, argumentos y rechazo de puertos ocupados. El arranque completo desde Windows y el QR en iPhone físico quedan pendientes.
- La API usa `America/Montevideo` para validar el día de ocurrencia frente a la apertura y al día actual. Se probaron las 21:43 de Uruguay (día siguiente UTC), las dos medianoches, el instante futuro y una fecha anterior a la apertura. Se preserva el instante original. El flujo **Reintentar observación** permite recuperar pendientes anteriores con ese mensaje de validación.
- En Chromium con Expo web y una campaña abierta se simuló el error anterior, se recargó la app con la foto y ubicación guardadas, se reintentó sin conexión y se perdió la respuesta tras el envío aceptado. Al recargar con acceso a la API quedó una sola observación en Razor y la cola vacía. Se comprobó el mismo identificador, instante, JPEG y GPS.
- Los estados de la app distinguen recepción confirmada, guardado local sin conexión y confirmación de un pendiente. Se verificó en Expo web una tarea nueva asignada desde Blazor, su aviso visible, la lectura y la ausencia de duplicados tras recargar. La consulta periódica se realiza con la app abierta. Las pruebas HTTP verifican permisos de operario, administrador y acceso anónimo. Push con la app cerrada queda pendiente de implementación y ensayo físico.
- El ensayo HTTPS privado en Linux, con dos cuentas y orígenes de loopback, aplicó cinco migraciones y rechazó la contraseña conocida de la demo pública. Se verificaron el mismo dato y JPEG, el reinicio de ambos procesos y la integridad del respaldo. Falta el host aprobado y el ensayo por dos redes reales.
- El prototipo de imagen ficticia se retiró y fue reemplazado por el [chat de datos](asistente.md).
- Se actualizaron las dependencias ASP.NET Core/EF de la API a 10.0.16 y se verificó compilación con SDK 10.0.405, sin advertencias. Pasaron 87 comprobaciones de negocio, 142 HTTP con API separada, 141 en modo local y la exportación de Expo para web, Android e iOS.

## Chat y despliegue gratuito

- En Chromium, el panel lateral de Razor consultó tareas y observaciones reales desde el cuaderno sin navegar a otra página. En Expo web, el operario vio solo su tarea asignada, eligió un potrero y consultó los registros autorizados. La API rechazó campañas ajenas y usuarios anónimos. El chat realiza consultas de solo lectura. La visión de fotos permanece no disponible.
- Se aplicó la migración inicial PostgreSQL en un motor 17.12 local y se ejecutó la suite HTTP con API separada (146 comprobaciones). Las cinco migraciones SQLite se conservan y se repitió la suite local (145 HTTP, 146 HTTP con API separada y 87 de negocio). Compilación sin errores ni advertencias y exportación de Expo para web, Android e iOS.
- Se ensayó la entrada `scripts/start-render.sh` sobre publicaciones Release con PostgreSQL, dos cuentas y dos orígenes de loopback, simulando la terminación HTTPS de un proxy. Dos envíos simultáneos con el mismo identificador produjeron una sola observación con foto y GPS. Se detuvieron ambos procesos y se levantaron desde otra carpeta sin archivos de datos. Persistieron el potrero, los bytes de la foto, la cookie, el bearer y la deduplicación. Se restauró un `pg_dump` en otra base local y coincidieron la huella de la foto, la migración y las claves de sesión.
- Se repitió la regresión de Expo web con fecha nocturna, foto y GPS simulado, offline y pérdida de respuesta. Razor mostró un solo registro. La lógica del lanzador también pasó la simulación de IPv4, puertos y aislamiento de variables PostgreSQL.
- El [plan Render Free y Supabase Free](render-supabase.md) queda preparado. Pendientes de aprobación y prueba real: cuentas y recursos Free, construcción de la imagen Docker en Render, TLS con Supabase, despertar tras suspensión, dos redes físicas y Expo Go en iPhone/Android.

## Búsqueda de observaciones y confirmación de envíos

- Se verificaron consultas de una descripción con tildes y errores simples, coincidencias múltiples con fechas y horas de Uruguay, búsqueda global de los últimos 15 minutos por recepción y ausencia de evidencia de un envío. Las pruebas comprobaron que un UUID de otra cuenta no confirma un envío y que no se consultan campañas ajenas.
- En Chromium se comprobó la lectura del borrador propio de IndexedDB, sin mostrar el de otra cuenta. Se abrió la observación exacta de otro cuaderno en la misma pestaña y se conservó el chat abierto con el historial. Al salir se limpió el historial y se conservaron otras claves de almacenamiento. Las preguntas viajan por POST con cuerpo JSON; se verificó que ni preguntas ni respuestas de prueba aparecen en los logs de Web y API. El ensayo del proveedor externo queda pendiente.
- Se diferenció un pendiente local de un registro recibido por el servidor. En Expo web se simuló una respuesta HTTP 200 sin identificador: el borrador siguió en la cola. Una consulta con el UUID propio comprobó la recepción exacta y el reintento confirmado dejó una sola observación con una foto y GPS en Razor. Se verificó el aviso de tarea solo para el operario asignado.
- Compilación sin errores ni advertencias. Pasaron 89 comprobaciones de negocio, 153 HTTP con SQLite y API separada, 152 en modo local y 153 HTTP con PostgreSQL. Se exportó Expo para web, Android e iOS. Quedan pendientes el ensayo físico de iPhone/Android y los avisos con la app cerrada.
- La configuración de Render Free y Supabase Free se conserva sin cambios de plan ni publicación. Falta la aprobación para crear los recursos gratuitos, el arranque real tras suspensión y el ensayo desde dos redes.

## Tanda 2: interfaz móvil y consultas naturales

- Inicio muestra la campaña preparada con acción principal, tareas de esa
  campaña, pendientes de la cola de este dispositivo y envíos confirmados
  durante esta sesión. Trabajo de campo agrupa foto, vista previa y GPS;
  Actualizar y Volver son acciones secundarias. La barra del chat no
  superpone el formulario y se oculta al escribir fuera del chat.
- En Expo web (Chromium, 390 × 844), se verificó el formulario con foto
  ficticia y GPS simulado, el guardado offline, la sincronización al
  reconectar y una única observación con foto accesible desde Blazor. Al
  reducir el alto a 460 píxeles se comprobó que la entrada y Enviar del
  chat siguen visibles. El teclado y la cámara físicos quedan pendientes.
- La prueba HTTP con demo temporal verificó que «¿Me llegó alguna tarea
  nueva?» devuelve las tareas autorizadas del operario, y que de dos
  observaciones recibidas hace 3 y 10 minutos solo la primera aparece al
  consultar hace 5 minutos; «recién» devuelve ambas. Se repitieron
  las pruebas de permisos, POST, logs y confirmación de UUID propio.
- 89 comprobaciones de negocio, 156 HTTP en SQLite local y 157 con API
  separada; exportaciones Expo web, iOS y Android. Se conservó la
  preparación PostgreSQL de la tanda anterior sin modificar su esquema.
- El [modelo local evaluado](asistente.md#evaluación-de-modelo-de-lenguaje-solo-prueba-local)
  no tuvo precisión suficiente; sigue activa la búsqueda por reglas, sin
  llamadas a servicios externos.

## Regresión del primer clic en Guardar jornada

- En Chromium, con un operario ficticio y la API detenida, el clic se perdía
  al reaparecer la barra del chat durante el desenfoque del texto.
- Expo web conserva ahora el espacio de la barra mientras se escribe.
  La prueba `tests/verify_jornada_browser.py` exige un solo pendiente con
  el identificador original después de recargar, y una sola jornada en
  el cuaderno tras reiniciar la API. No se conecta a la base de trabajo.
- Pendiente manual: teclado de iPhone físico, con el mismo recorrido.

## Envíos de Campo y asignaciones en Expo

El guardado local de Campo no es una recepción en SIGA. Con dos cuentas de operario
ficticias y una base temporal se probó guardar dos tareas y una jornada ligada a
la primera con la API detenida. Sincronizar explica la falta de conexión y no
elimina los datos. Al restaurar la API, las tres operaciones quedan confirmadas
una vez y volver a sincronizar no las duplica. También se reprodujo una respuesta
HTTP 200 sin identificador después de guardar en el servidor: el pendiente se
conserva hasta recuperar el recibo por su UUID.

En un ensayo aparte se creó una tarea desde Cuaderno → Planificar tarea, eligiendo
la cuenta autorizada. Con ambas sesiones Expo web abiertas, solo el operario
asignado recibió el aviso (consulta cada 15 segundos) y vio la tarea al tocar
Actualizar tareas. Una tarea sin cuenta asignada no aparece en otro operario.

La prueba física sigue pendiente: repetir en iPhone con acceso a la misma API y
la cuenta asignada. Los avisos son dentro de la aplicación, no push con la app cerrada.

Problemas y resultados es un informe de consulta. Sus campos filtran datos ya
registrados; las observaciones y las evaluaciones se cargan desde el Cuaderno.

## Mis tareas y reintento automático

Inicio consulta todas las tareas abiertas asignadas a la cuenta, sin depender
de la campaña preparada. Mis tareas muestra fecha, campaña y potrero; Ver tarea
abre las instrucciones y la jornada correcta. Marcar un aviso como leído
no altera la lista. La última lista se guarda por cuenta y servidor; si está
desactualizada se indica. Para registrar offline en una campaña, preparala antes
con conexión. Si aún no está preparada, se puede leer el detalle guardado, no
registrar una jornada desde el detalle hasta prepararla. El texto sin guardar
se conserva al cambiar campaña o tarea durante la sesión; las jornadas ya
guardadas permanecen en la cola durable, también después de recargar.

Expo y Campo reintentan al guardar o si falta conexión/confirmación, con una pausa
de 12 segundos después de un fallo temporal. Se conserva el UUID de la operación.
Un error de datos o permisos queda visible para revisión; no se envía en bucle.
El botón Reintentar ahora permite adelantar un nuevo intento. No se requiere
cambiar de Wi-Fi para recuperar los pendientes.

Ensayo físico pendiente: ingresar al iPhone como operario sin campaña preparada,
ver el contador y dos tareas de distintas campañas, abrir desde la lista y desde
el aviso, marcar como leído, escribir una jornada y tocar Guardar jornada con
el teclado abierto mientras la API está detenida. Restablecer la API sin tocar
el botón de reintento y revisar el cuaderno de Blazor: una sola jornada.

## Cuaderno web: secciones y filtro general

- Al entrar a una campaña se abre Observaciones. Las jornadas se despliegan
  debajo de su tarea; los filtros de ejecución usan el día trabajado y los de
  observaciones el día de ocurrencia en Uruguay. Los formularios permanecen
  abiertos al alternar secciones del mismo cuaderno.
- Registro de la tarea y recepción de la jornada muestran la hora de Uruguay
  a partir de las marcas de tiempo del servidor que ya existían en la base.
  No cambian las fechas prevista o de ejecución, ni se requiere una migración.
- El costo de campaña suma jornadas activas por moneda, sin mezclar USD y UYU
  ni depender de los filtros de las otras secciones. En la empresa, el informe
  Problemas, resultados y costos permite consultar todos los establecimientos
  autorizados o seleccionar establecimiento, potrero y campaña. El cambio de
  un filtro superior limpia los filtros dependientes.
- Ver observación desde el chat abre el cuaderno del registro exacto en la
  misma pestaña y restablece los filtros de observaciones. Si el registro
  llegó después de abrir el cuaderno, se vuelve a consultar el servidor.
  El historial permanece en el chat y no se descarta el formulario abierto
  si el destino es la misma campaña.

Para repetir con SQLite temporal, compilar en Debug y ejecutar
`python tests/verify_cuaderno_browser.py` con Playwright y Chromium. El ensayo
usa cuatro campañas, dos monedas, una observación con foto y GPS, una inactiva
y cuentas de administrador, agronomía y operario. Comprueba los filtros, las
horas, los totales y la navegación sin compartir datos privados.

## Chat: demo opcional de Gemini

La búsqueda local incorpora día, intervalo en hora de Uruguay y potrero.
Distingue ocurrencia y recepción incluso si la fecha es distinta.
En una base temporal se verificaron ambos relojes y el intervalo [14:00, 16:00),
dos formulaciones, ausencia de resultados y dos cuentas aisladas.
El transporte Gemini simulado se probó en los dos clientes; el modelo solo
puede proponer filtros. SIGA consulta y confirma sus registros.

La imagen sintética de demo se identifica por SHA-256 y solo puede analizarse
a petición de una cuenta autorizada. La API rechaza cualquier otra imagen.
Se verificó la foto original, respuesta inválida, caída, HTTP 429 y operación
sin clave. La prueba del modelo de producción está pendiente: no hay clave
ni confirmación de cupo gratuito. Por defecto la integración queda apagada.
No se registran preguntas, imágenes, respuestas ni claves en logs locales.
La prueba física de Expo Go y la prueba con proveedor real quedan pendientes.
Pasos en [Chat de SIGA](asistente.md#demo-gemini-35-flash-lite-opcional).

## Chat: ayuda y resumen del potrero

El asistente de lectura incorpora una guía de las pantallas actuales y
resúmenes autorizados de campañas, tareas y observaciones. La ayuda de
costos calcula los importes por moneda desde el Cuaderno y abre la sección
correcta; en Expo se puede consultar el detalle de campaña o tarea.
El contexto se obtiene de la pantalla, sin exigir selector. Si falta
contexto o un nombre es ambiguo se pregunta cuál. El primer clic habilitado
del botón web abre el panel; una franja sin observaciones no se interpreta
como consulta de confirmación de envío.

La prueba `tests/verify_chat_ayuda.py` utiliza un transporte Gemini
ficticio y una base temporal. Se conserva la integración gratuita opcional
y la foto sintética autorizada. No se mandaron datos a Google en esta tanda;
la nueva clasificación con proveedor real queda por probar con la clave
del proyecto gratuito que el usuario ya verificó en la tanda anterior.

## Ensayo en Windows

1. Extraé el ZIP en una carpeta nueva o actualizá la rama `avance/api-independiente` con **Pull origin**. Para ensayar web y móvil juntos, ejecutá el lanzador del [README](../README.md#arrancar-web--api--expo-con-un-comando) y dejá Visual Studio abierto para consultar código. Para ensayar Web y API por separado de Expo, también podés usar el perfil de solución **SIGA Web + API**. Cerrá la ejecución anterior antes de iniciar otra.
2. Ingresá como administrador de demo. En **Agro Norte → La Esperanza**, creá un potrero con nombre, superficie y referencia de límites. Si vas a probar un establecimiento nuevo, hacelo desde la ficha de empresa y comprobá que su propio punto aparezca incluso antes de crearle potreros.
3. En **Mapa**, filtrá por el potrero nuevo. Tocá **Establecer ubicación**, hacé clic, confirmá el punto mostrado y guardá. Recargá y usá **Ubicar potrero** para centrarlo. Mové el punto con **Editar ubicación** y guardá. Volvé a editar, elegí otro punto y cancelá. La última ubicación guardada tiene que conservarse.
4. En la ficha, editá el potrero dejando vacío el motivo. En el mapa, intentá guardar un límite con un motivo de cuatro caracteres. Verificá que el mensaje aparezca al lado del campo y que puedas corregir a cinco caracteres y guardar desde la misma pantalla. Probá también 300 y 301. Mantené el depurador activo. Si Visual Studio se detiene en una excepción, anotá la acción y la línea y pulsá **F5** para distinguir una pausa al lanzamiento de un error de la aplicación. La pausa del depurador queda pendiente de verificar en Windows.
5. En una sesión aparte, ingresá como técnico de demo y después como operario asignado a **La Esperanza**. El potrero debe seguir visible. Las acciones de alta y de edición del punto corresponden al administrador. Para comprobarlo también en el servidor, ejecutá `python tests/verify_http.py --api-separada` tras compilar en Debug. Ingresá la contraseña de demo cuando la prueba la pida.
6. Registrá el resultado y el commit. Si hay un problema, anotá el paso, la cuenta utilizada y el mensaje que aparece.

## Ensayo pendiente en iPhone físico

1. En la misma Wi-Fi, levantá [API, Blazor y Expo](../README.md#arrancar-web--api--expo-con-un-comando). Usá la IPv4 de la PC como URL de API y mantené la misma cuenta durante el ensayo. Confirmá en Safari que la URL de SIGA responde. Una respuesta HTTP como 401 al visitar `/api/empresas` confirma que se llegó al servidor.
2. En Blazor, abrí una campaña y asignale una tarea al operario de prueba. En Expo Go, ingresá como ese operario, prepará la campaña y tocá **Actualizar tareas**. Con la campaña guardada, cortá Wi-Fi y datos móviles. Tomá una foto con GPS, guardá la observación y la jornada y comprobá que queden en **Pendientes de campo**. Para la jornada, dejá el teclado abierto y el foco en **Trabajo realizado**: tocá **Guardar jornada** una sola vez y verificá que se cierre el formulario y aparezca un único pendiente.
3. Reabrí la app y verificá que los dos borradores se conservan. Si Expo Go necesita Metro para abrir, volvé a conectar el teléfono y mantené solo la API detenida durante la reapertura. Revisá si aparece la miniatura o su aviso de vista previa.
4. Restablecé la API en la misma URL. Probá primero el reintento automático con la app abierta y, en otro envío, tocá **Reintentar ahora**. La cola debe quedar vacía y el cuaderno de Blazor debe mostrar una observación con foto y coordenadas y una jornada por envío. Repetí cambiando o cancelando la tarea antes de sincronizar. La tarea vigente permite revisar y confirmar el reenvío. Para una cancelada, el borrador queda **Para revisar**.
5. Comprobá que el aviso **Nueva tarea** aparezca al asignarla al operario desde Blazor con Expo abierto. Marcá como leído, recargá y verificá que no se repita.
6. Con la cola anterior en **Para revisar** por el error de fecha, usá **Reintentar observación** al recuperar acceso a la misma URL y cuenta. Debe conservar la foto y el identificador del pendiente.
7. Con conexión, abrí otra jornada y escribí sin guardar. En Blazor cambiá las instrucciones y tocá **Actualizar tareas** en Expo. Deben aparecer las instrucciones nuevas y mantenerse tu texto. Repetí con otra tarea que se cancele o reasigne mientras escribís. La app debe explicar la causa y deshabilitar **Guardar jornada** sin limpiar el formulario.

8. En Inicio, comprobá la tarjeta de campaña y el resumen. Entrá a Trabajo de campo y escribí con el teclado abierto: el botón del chat no debe tapar controles. Abrí el chat y verificá que el teclado no tape la entrada ni Enviar. Preguntá «¿Me llegó alguna tarea nueva?» con el operario y «¿Qué observaciones te llegaron hace 5 minutos?». Tocá **Chat SIGA** abajo a la derecha. Preguntá por una descripción concreta (por ejemplo, «te llegó la observación prueba ofline»). Verificá que muestre solo las coincidencias, con ambas fechas y el potrero. Si está en la cola, debe aparecer aparte como pendiente. En Blazor, preguntá por observaciones recibidas «en estos minutos», abrí una fuente y comprobá que el chat siga abierto en la misma pestaña.

## Verificación de la presentación online (13/12/2026)

Demo HTTPS: [SIGA online](https://siga-demo-k3tn.onrender.com/). Se probó el
servicio Render Free conectado a PostgreSQL Supabase Free con TLS verificado.
El Cuaderno mostró una única jornada del operario asignado, recibida a las
17:16:34 de Uruguay, y conservó una observación con foto tras el despliegue
posterior. El equipo informó la prueba en Expo Go con datos móviles. Gemini
respondió a una consulta ficticia desde la web con la interpretación verificada
por SIGA; la búsqueda por reglas sigue operativa. No se incluyeron claves en
el repositorio. Ver [evidencias y pendientes online](render-supabase.md#estado-del-ensayo).

## Entrega

- [Documento del obligatorio](obligatorio.md) con actores, requisitos, reglas, modelo, historias, alcance y propuesta técnica.
- Confirmar con las consignas de las materias el formato de entrega y la respuesta del formulario de Móviles sobre IA y creación de tareas nuevas desde el celular.
