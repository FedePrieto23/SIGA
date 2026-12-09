# SIGA — Control de entrega

Usá datos ficticios y registrá el commit exacto del ensayo. La instalación limpia con Blazor, API separada, SQLite y Expo web se verificó en Linux. La ubicación de potreros se probó con Chromium. El equipo confirmó en Windows que **+ Nuevo potrero** aparece y funciona con la cuenta administradora y que el potrero permanece después de reiniciar SIGA. Quedan pendientes la repetición del mapa en Windows y parte del recorrido con iPhone físico.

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

## Ensayo en Windows

1. Actualizá la rama `avance/api-independiente` con **Pull origin**. Abrí `SIGA.slnx` en Visual Studio y usá el perfil **SIGA Web + API**. Si preferís las terminales, seguí el [README](../README.md#arrancar-la-demo). Esperá a que escuchen la web en el puerto 5186 y la API en el 5188.
2. Ingresá como administrador de demo. En **Agro Norte → La Esperanza**, creá un potrero con nombre, superficie y referencia de límites. Si vas a probar un establecimiento nuevo, hacelo desde la ficha de empresa y comprobá que su propio punto aparezca incluso antes de crearle potreros.
3. En **Mapa**, filtrá por el potrero nuevo. Tocá **Establecer ubicación**, hacé clic, confirmá el punto mostrado y guardá. Recargá y usá **Ubicar potrero** para centrarlo. Mové el punto con **Editar ubicación** y guardá. Volvé a editar, elegí otro punto y cancelá. La última ubicación guardada tiene que conservarse.
4. En la ficha, editá el potrero dejando vacío el motivo. En el mapa, intentá guardar un límite con un motivo de cuatro caracteres. Verificá que el mensaje aparezca al lado del campo y que puedas corregir a cinco caracteres y guardar desde la misma pantalla. Probá también 300 y 301. Mantené el depurador activo. Si Visual Studio se detiene en una excepción, anotá la acción y la línea y pulsá **F5** para distinguir una pausa al lanzamiento de un error de la aplicación. La pausa del depurador queda pendiente de verificar en Windows.
5. En una sesión aparte, ingresá como técnico de demo y después como operario asignado a **La Esperanza**. El potrero debe seguir visible. Las acciones de alta y de edición del punto corresponden al administrador. Para comprobarlo también en el servidor, ejecutá `python tests/verify_http.py --api-separada` tras compilar en Debug. Ingresá la contraseña de demo cuando la prueba la pida.
6. Registrá el resultado y el commit. Si hay un problema, anotá el paso, la cuenta utilizada y el mensaje que aparece.

## Ensayo pendiente en iPhone físico

1. En la misma Wi-Fi, levantá [API, Blazor y Expo](../README.md#arrancar-la-demo). Usá la IPv4 de la PC como URL de API y mantené la misma cuenta durante el ensayo. Confirmá en Safari que la URL de SIGA responde. Una respuesta HTTP como 401 al visitar `/api/empresas` confirma que se llegó al servidor.
2. En Blazor, abrí una campaña y asignale una tarea al operario de prueba. En Expo Go, ingresá como ese operario, prepará la campaña y tocá **Actualizar tareas**. Con la campaña guardada, cortá Wi-Fi y datos móviles. Tomá una foto con GPS, guardá la observación y la jornada y comprobá que queden en **Pendientes de campo**.
3. Reabrí la app y verificá que los dos borradores se conservan. Si Expo Go necesita Metro para abrir, volvé a conectar el teléfono y mantené solo la API detenida durante la reapertura. Revisá si aparece la miniatura o su aviso de vista previa.
4. Restablecé la API en la misma URL. Probá primero el reintento automático con la app abierta y, en otro envío, tocá **Sincronizar ahora**. La cola debe quedar vacía y el cuaderno de Blazor debe mostrar una observación con foto y coordenadas y una jornada por envío. Repetí cambiando o cancelando la tarea antes de sincronizar. La tarea vigente permite revisar y confirmar el reenvío. Para una cancelada, el borrador queda **Para revisar**.
5. Con conexión, abrí otra jornada y escribí sin guardar. En Blazor cambiá las instrucciones y tocá **Actualizar tareas** en Expo. Deben aparecer las instrucciones nuevas y mantenerse tu texto. Repetí con otra tarea que se cancele o reasigne mientras escribís. La app debe explicar la causa y deshabilitar **Guardar jornada** sin limpiar el formulario.

## Entrega

- [Documento del obligatorio](obligatorio.md) con actores, requisitos, reglas, modelo, historias, alcance y propuesta técnica.
- Confirmar con las consignas de las materias el formato de entrega y la respuesta del formulario de Móviles sobre IA y creación de tareas nuevas desde el celular.
