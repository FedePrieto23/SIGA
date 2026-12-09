# SIGA: control para la entrega

Usá datos de demostración. La revisión base corresponde a `4f5e348`. La corrección del mapa se verificó después en Chromium; ninguna de las dos revisiones reemplaza el ensayo final en Windows y en un iPhone.

| Pedido | Evidencia | Antes de entregar |
| --- | --- | --- |
| Gestionar empresas, establecimientos, potreros y campañas | Instalación limpia en Linux con Blazor, API separada y SQLite. Se creó un potrero y se consultó desde Expo web. En Windows, el equipo confirmó que el catálogo cargó al iniciar la API. | Repetir en Windows el recorrido completo: alta, recarga, validación y consulta con otra cuenta. |
| Ubicar un establecimiento haciendo clic en el mapa | En Chromium se eligió un punto, se guardó y se comprobó que se muestra aun sin potreros. También se probó editar a mano, quitar el punto y conservar la cuadrícula si falla el mapa base. | Repetir la prueba en Windows. El punto del establecimiento no sustituye los límites del potrero. |
| Registrar observaciones con foto y ubicación sin conexión | En Expo web se adjuntó una foto, se simuló el GPS y se guardó sin API. El borrador sobrevivió a la recarga y la observación apareció una sola vez en Blazor. | Repetir en un iPhone físico con cámara, GPS y corte de red. |
| Registrar jornadas offline sin perder ni duplicar | Se verificó que se puede reenviar una jornada de una tarea vigente que cambió y que el borrador se conserva si la tarea se cancela. También se probó la recuperación ante una sesión vencida simulada. | Repetir en iPhone. Confirmar si la consigna de Móviles también exige crear tareas nuevas sin conexión. |
| Consultar historial, intervenciones, resultados y costos | El cuaderno, el historial y los informes están implementados. En la revisión base pasaron 84 pruebas de negocio, 109 HTTP con API separada y 108 HTTP en modo local. | Mostrar un evento con foto, la tarea asociada, el resultado y el costo desde un perfil autorizado. |

## Orden para el ensayo

1. Levantá API y Blazor según el [README](../README.md). Como administrador, entrá a **Agro Norte → Explorar → La Esperanza → + Nuevo potrero**. La empresa y el establecimiento tienen que estar activos.
2. Da de alta un establecimiento desde el mapa. Mostrá su punto al recargar y enseñá cómo se consulta desde la API. Registrá un potrero y una campaña, o usá un cuaderno con una intervención de demo para la defensa.
3. En iPhone, prepará una campaña con conexión. Cortá la red y guardá una observación con foto y ubicación y una jornada. Reconectá con la misma cuenta y URL de API y comprobá que cada registro aparezca una sola vez en Blazor.
4. Anotá el commit probado y distinguí en el informe las verificaciones en navegador de las hechas en el dispositivo físico.

## Documentación y alcance

- Retomar el borrador `material/SIGA-analisis-inicial.md`, identificado en el informe **SIGA / Paisaje Salvia: revisión del obligatorio** (17 de noviembre). Actualizar actores, requisitos funcionales y no funcionales, reglas, modelo de datos, historias con criterios, dudas y alcance. Alinear la propuesta con Blazor, API, Expo y SQLite.
- Confirmar en la consigna de cada materia el formato de entrega y, si corresponde, lo que se declaró en el formulario de Móviles. No dar por requeridos IA ni repositorios separados sin confirmación.
- La primera versión cubre cultivos agrícolas. No agregar gestión ganadera, drones, sensores o satélite como condición para cerrar esta entrega.
