# Chat de SIGA

El botón **Chat SIGA** abre un panel lateral en Blazor y una pantalla de chat en Expo. Ambos consultan la misma API autenticada y las mismas reglas de acceso que el directorio y el cuaderno. Se admiten preguntas de hasta 300 caracteres y se muestran hasta 20 fuentes por respuesta.

- **¿Qué tareas me quedan?** Administración y agronomía consultan tareas vigentes que pueden gestionar. Operarios y contratistas consultan sus tareas asignadas. Las fuentes indican fecha, campo, potrero, campaña e instrucciones.
- **¿Qué observaciones hay en este potrero?** Se elige un potrero autorizado o se toma el de la pantalla de campaña. Se consultan observaciones activas, con fecha operativa de Uruguay, descripción, cantidad de fotos y origen en el cuaderno.
- El chat interpreta estas consultas en forma determinista, con datos actuales de SIGA. Si no reconoce la pregunta, ofrece las consultas disponibles. Es de lectura y no ejecuta modificaciones.

## Visión de fotos y costo

**Análisis de fotos no disponible.** Se retiró la hoja ficticia. La opción actual de chat de datos funciona sin servicios de IA externos y su consumo de tokens es cero. No se ha verificado una integración de visión gratuita que pueda utilizarse en el despliegue sin crear otra cuenta o clave. Una futura integración debe validar acceso a una foto guardada, usar una copia reducida y describir lo observable con límites claros, sin diagnosticar ni enviar evidencia real hasta disponer de autorización y condiciones de uso adecuadas.
