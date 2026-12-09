# SIGA — Control de entrega

Usá datos ficticios y registrá el commit exacto del ensayo. La instalación limpia con Blazor, API separada, SQLite y Expo web se verificó en Linux. La ubicación de potreros se probó con Chromium. El equipo confirmó en Windows que **+ Nuevo potrero** aparece y funciona con la cuenta administradora. Quedan pendientes la repetición del flujo completo del mapa en Windows y el ensayo en iPhone físico.

## Estado frente a la consigna

| Pedido | Función y evidencia | Pendiente |
| --- | --- | --- |
| Gestionar el territorio y controlar accesos | Blazor permite administrar establecimientos, potreros, campañas y usuarios. Expo consultó un potrero creado desde Blazor. | Repetir el recorrido en Windows con las cuentas de demo. |
| Ubicar establecimientos y potreros en el mapa | En Chromium se creó un potrero sin coordenadas, se eligió un punto, se recargó y se centró el mapa. Mover y cancelar conservaron el polígono y el punto del establecimiento. Técnico y operario reciben HTTP 403 al intentar cambiar el punto. | Repetir los clics y la recarga con el navegador de Windows. |
| Guardar observaciones y evidencias sin red | En Expo web se adjuntó una foto, se simularon coordenadas y se guardó con la API inaccesible. El borrador sobrevivió a la recarga y Blazor mostró un solo registro. | Probar cámara, GPS y corte real de red en iPhone. |
| Registrar trabajo offline y sincronizar sin duplicados | Una jornada de tarea vigente que cambió se pudo revisar y reenviar. Si la tarea se canceló o se cambió su asignación, el borrador siguió disponible. | Repetir en iPhone y confirmar el alcance de creación de tareas nuevas desde el móvil. |
| Consultar historial, intervenciones, resultados y costos | El cuaderno, el historial y los informes están implementados y cubiertos por comprobaciones de negocio y HTTP. | En la defensa, mostrar una observación con foto, la tarea asociada, su resultado y el costo desde un perfil autorizado. |

## Validación del motivo

En la versión `b5059b7`, Chromium reprodujo el mensaje «Explicá el motivo del cambio en entre 5 y 300 caracteres» al editar un potrero sin motivo y al guardar un límite con solo espacios. La API devolvió HTTP 400 con el mensaje y conservó los datos. Crear el potrero y establecer o mover su punto de referencia funcionaron sin pedir motivo.

La edición de ficha y el guardado de límites ahora muestran el error al lado del motivo, antes de enviar. Conservan el texto, los datos de la ficha o el polígono en edición para poder corregirlos y guardar desde la misma pantalla. El servidor conserva sus validaciones y la auditoría de los cambios válidos. En Chromium se probaron motivo vacío, solo espacios, 4, 5, 300 y 301 caracteres en ambos flujos. Los inválidos quedaron en el formulario sin enviar cambios. Las pruebas HTTP confirmaron que tampoco se guardan ni generan auditoría si se envían directamente a la API. Pasaron 84 comprobaciones de negocio, 135 HTTP con API separada y 134 en modo local.

## Ensayo en Windows

1. Actualizá la rama `avance/api-independiente` con **Pull origin**. Abrí `SIGA.slnx` en Visual Studio y usá el perfil **SIGA Web + API**. Si preferís las terminales, seguí el [README](../README.md#probar-siga-en-expo). Esperá a que escuchen la web en el puerto 5186 y la API en el 5188.
2. Ingresá como administrador de demo. En **Agro Norte → La Esperanza**, creá un potrero con nombre, superficie y referencia de límites. Si vas a probar un establecimiento nuevo, hacelo desde la ficha de empresa y comprobá que su propio punto aparezca incluso antes de crearle potreros.
3. En **Mapa**, filtrá por el potrero nuevo. Tocá **Establecer ubicación**, hacé clic, confirmá el punto mostrado y guardá. Recargá y usá **Ubicar potrero** para centrarlo. Mové el punto con **Editar ubicación** y guardá. Volvé a editar, elegí otro punto y cancelá. La última ubicación guardada tiene que conservarse.
4. En la ficha, editá el potrero dejando vacío el motivo. En el mapa, intentá guardar un límite con un motivo de cuatro caracteres. Verificá que el mensaje aparezca al lado del campo y que puedas corregir a cinco caracteres y guardar desde la misma pantalla. Probá también 300 y 301. Mantené el depurador activo. Si Visual Studio se detiene en una excepción, anotá la acción y la línea y pulsá **F5** para distinguir una pausa al lanzamiento de un error de la aplicación. La pausa del depurador queda pendiente de verificar en Windows.
5. En una sesión aparte, ingresá como técnico de demo y después como operario asignado a **La Esperanza**. El potrero debe seguir visible. Las acciones de alta y de edición del punto corresponden al administrador. Para comprobarlo también en el servidor, ejecutá `python tests/verify_http.py --api-separada` tras compilar en Debug. Ingresá la contraseña de demo cuando la prueba la pida.
6. Registrá el resultado y el commit. Si hay un problema, anotá el paso, la cuenta utilizada y el mensaje que aparece.

## Ensayo pendiente en iPhone físico

1. Con la PC y el iPhone en la misma Wi-Fi, seguí el [arranque por red local del README](../README.md#probar-siga-en-expo). Usá la IPv4 de la PC como URL de API en Expo y abrí el QR con la cámara del iPhone.
2. En Blazor, prepará una campaña abierta y asigná una tarea a una cuenta de prueba de operario en **La Esperanza**. En el iPhone, iniciá sesión con esa cuenta, abrí el potrero y prepará la campaña. Verificá permisos de cámara y ubicación.
3. Cortá Wi-Fi y datos móviles. Guardá una observación con foto y GPS, y una jornada. Confirmá que ambas queden pendientes. Cerrá y reabrí Expo Go. Si Expo Go necesita red para descargar el código de Metro, mantené la API inaccesible mientras reabrís el proyecto y anotá esa condición en el resultado.
4. Reconectá a la misma API con la misma cuenta y sincronizá. En Blazor, comprobá que haya una sola observación con su foto y coordenadas, y una sola jornada. Para verificar el conflicto, cambiá una tarea vigente desde Blazor antes de reconectar el móvil y usá **Consultar estado de la tarea → Confirmar reenvío**.

## Entrega

- [Documento del obligatorio](obligatorio.md) con actores, requisitos, reglas, modelo, historias, alcance y propuesta técnica.
- Confirmar con las consignas de las materias el formato de entrega y la respuesta del formulario de Móviles sobre IA y creación de tareas nuevas desde el celular.
