# SIGA — Documento del obligatorio

SIGA reúne la historia del trabajo agrícola por empresa, establecimiento, potrero y campaña. El cliente necesita saber qué ocurrió en el cultivo, quién lo observó, qué intervención se realizó, cuánto costó y qué resultado tuvo. El punto de partida es la consigna `Obligatorio Andres (1).docx`, la reunión transcrita con el cliente y las correcciones del profesor sobre el mapa.

## Actores

| Actor | Responsabilidad en SIGA |
| --- | --- |
| Administrador general | Administra las empresas de la plataforma. Aplica el alcance que corresponde a su cuenta. |
| Administrador de empresa | Gestiona el territorio y las asignaciones de su empresa. Establece o cambia el punto de referencia de un potrero. |
| Ingeniero agrónomo | En sus establecimientos asignados, consulta observaciones, administra campañas e intervenciones y evalúa los resultados. |
| Operario | Registra observaciones con evidencia y jornadas de tareas asignadas desde el móvil, incluso sin conexión. |
| Contratista | Consulta el trabajo asignado y registra su ejecución según los permisos de la cuenta. |

## Requisitos funcionales

| ID | Requisito |
| --- | --- |
| RF01 | Identificar la cuenta y limitar lectura y modificación por empresa, rol y asignación a establecimientos. |
| RF02 | Gestionar empresas, establecimientos y potreros con responsable, superficie, referencias, historial y estado. |
| RF03 | Abrir y cerrar campañas por potrero, con cultivo, fechas, resultado y producción cuando corresponda. |
| RF04 | Registrar observaciones con descripción, autor, fecha, fotos y ubicación. Conservar los metadatos disponibles de cada foto. |
| RF05 | Planificar intervenciones independientes o asociadas a una observación, asignarlas y registrar su ejecución por jornadas. |
| RF06 | Registrar insumos, maquinaria, costos y evaluaciones posteriores del resultado. |
| RF07 | Guardar observaciones y trabajo de campo sin red y sincronizarlos con la API cuando vuelva la conexión. |
| RF08 | Consultar historial del potrero, problemas frecuentes, intervenciones, costos y resultados. |
| RF09 | Consultar establecimientos, potreros y eventos en el mapa. El administrador puede ubicar un potrero por clic después de crearlo. |
| RF10 | Rectificar o inactivar registros conservando la evidencia y la auditoría. |

## Requisitos no funcionales

- **Autorización.** La API aplica el alcance al consultar o guardar. Las pantallas habilitan las acciones según ese mismo alcance.
- **Persistencia y sincronización.** Un borrador de campo debe sobrevivir a una recarga. Reintentar una operación confirmada debe devolver el registro existente.
- **Integridad.** Las guardas comprueban relaciones, rangos y versiones. Un formulario desactualizado obliga a consultar el cambio antes de reenviar.
- **Trazabilidad.** Los cambios importantes conservan autor, fecha, valores anteriores y nuevos. La evidencia inactivada sigue disponible en el historial.
- **Reproducción.** La instalación de demo se puede repetir desde una copia limpia. El ensayo de permisos de cámara, GPS y red en el iPhone queda pendiente.

## Reglas de negocio

1. El potrero pertenece a un establecimiento y conserva su historia entre campañas. Su punto de referencia es opcional al darlo de alta.
2. El punto del potrero, su polígono y el punto del establecimiento se guardan por separado. Seleccionar o cancelar un punto en el mapa no modifica los otros datos.
3. El punto del potrero solo lo establece o modifica un administrador con acceso al establecimiento y territorio activo. El servidor rechaza coordenadas incompletas o fuera de rango y versiones anteriores del registro.
4. Una observación describe un hecho. Una intervención define trabajo y puede tener varias jornadas. La evaluación posterior registra el resultado y el tiempo transcurrido desde la última ejecución.
5. Un operario registra la ejecución de sus tareas asignadas. Si una de ellas cambia, puede consultar su estado actual y confirmar el reenvío. Si se canceló o dejó de estar asignada, la app conserva el borrador.
6. Los costos usan recursos, cantidades y precios registrados en la jornada. Los informes respetan los permisos de la cuenta.
7. Inactivar un registro conserva su historia. Las correcciones de datos agrícolas dejan constancia de los valores previos.

## Entidades y relaciones principales

| Entidades | Relación |
| --- | --- |
| Empresa, establecimiento, potrero y campaña | Una empresa tiene establecimientos, cada establecimiento contiene potreros y cada potrero puede tener varias campañas a lo largo del tiempo. |
| Usuario, pertenencia a empresa y asignación a establecimiento | La pertenencia define el rol en la empresa. La asignación delimita en qué establecimientos opera la cuenta. |
| Campaña, evento y fotografía | Una campaña reúne eventos. Cada evento puede tener fotos con metadatos de captura y recepción. |
| Campaña, tarea, jornada, recurso y evaluación | La tarea pertenece a la campaña y puede vincularse a un evento. Sus jornadas registran el trabajo y sus recursos. Las evaluaciones registran el resultado posterior. |
| Registro de auditoría y operación móvil | La auditoría conserva los cambios. La operación móvil identifica un envío para reconocer reintentos de la misma cuenta. |

## Historias y criterios de aceptación

| Historia | Criterio de aceptación |
| --- | --- |
| Como administrador quiero dar de alta un potrero y ubicarlo luego. | Se guarda sin coordenadas y aparece en el mapa. Puedo elegir un punto, guardarlo y, después de recargar, centrar el mapa en él. Cancelar una edición conserva el punto guardado. |
| Como técnico quiero consultar mi territorio asignado. | Puedo ver los potreros y centrar los que tienen punto. No aparecen acciones de alta o edición del punto y la API rechaza esas escrituras. |
| Como operario quiero guardar una observación con evidencia durante una recorrida. | Con una campaña preparada y la API inaccesible, guardo descripción, foto y coordenadas. Al reconectar, el cuaderno muestra una sola observación con la evidencia. |
| Como operario quiero informar el trabajo ejecutado. | Una jornada se conserva al reabrir la app. Si la tarea sigue vigente y asignada, puedo revisar el cambio y confirmar el envío. Si dejó de estar disponible, el pendiente se conserva y explica el motivo. |
| Como agrónomo quiero consultar qué pasó y si la intervención resolvió el problema. | Puedo abrir el cuaderno de la campaña y consultar observaciones, jornadas, recursos, resultados y costos según mis permisos. |
| Como administrador quiero rastrear una corrección. | El historial muestra quién cambió el registro, cuándo ocurrió y cuáles eran sus valores anterior y posterior. |

## Alcance de la primera versión y dudas abiertas

La primera versión cubre cultivos agrícolas, gestión del territorio y usuarios, campañas, observaciones con evidencias, intervenciones, jornadas, evaluaciones, costos, mapa e historial. La planificación de tareas está en Blazor. Expo permite registrar observaciones y jornadas de tareas asignadas. Inventario de insumos, ganadería, drones, sensores e imágenes satelitales quedan fuera del alcance inicial.

Antes de ampliar la versión, quedan por confirmar la respuesta final del formulario de Móviles sobre IA y sobre la creación de tareas nuevas desde el celular. También conviene acordar las reglas para reapertura de campañas, cultivos simultáneos y excepciones de asignación de trabajos menores.

## Propuesta técnica y verificación

- **Siga.Web** es la aplicación Blazor. **Siga.Api** concentra los servicios de negocio, las rutas HTTP y la persistencia con Entity Framework Core. **Siga.Mobile** es la aplicación React Native con Expo.
- Blazor consume la API en los recorridos de catálogo y mapa. Algunas pantallas del cuaderno usan los mismos servicios de negocio en el servidor. Expo consulta y sincroniza por HTTP. La demo comparte una base SQLite con migraciones.
- Para la defensa, el recorrido principal es **crear un potrero → ubicarlo en el mapa → preparar su campaña en Expo → sincronizar evidencia y trabajo → consultar el cuaderno en Blazor**. El [control de entrega](entrega.md) indica qué se verificó y cómo repetir las pruebas en Windows y en iPhone.
