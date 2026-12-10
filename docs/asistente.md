# Asistente de observaciones

El prototipo **Asistente (demo)** de Blazor y Expo usa la misma consulta autenticada de SIGA, `GET /api/asistente/demo`. Muestra una hoja ilustrada ficticia y tres textos fijos: qué se ve, qué no se puede concluir y qué revisar en campo. No analiza fotos reales, no llama a un modelo y no modifica los registros.

Para activar visión real, el siguiente bloque debe implementar:

- Selección de una foto guardada por su identificador. El servicio reutiliza `CatalogoService.Foto` para comprobar los permisos antes de leerla. La API reduce una copia a un máximo de 512 × 512 px y conserva el original con su huella.
- Solicitud desde ambas interfaces a un único endpoint autenticado. Clave y modelo configurados solo en el servidor, sin incluirlos en Git ni en Expo. Desactivar llamadas si no hay una configuración aprobada.
- Respuesta breve en tres apartados, sin señalar diagnósticos o tratamientos como hechos. La persona decide qué registrar. No se conceden herramientas para modificar tareas, observaciones ni costos.
- Antes de enviar, reservar un cupo de uso en el servidor por usuario y día de Uruguay (por ejemplo, 10 consultas diarias), de forma atómica. Limitar longitud de entrada, una imagen por consulta y hasta 300 tokens de salida total. Registrar consumo y bloquear solicitudes al agotar el límite, sin guardar las imágenes en el historial del proveedor si permite desactivarlo.

## Estimación orientativa (USD)

GPT-5.6 Luna admite visión y es una opción económica a evaluar. Para una imagen de 512 × 512 px hay 256 parches de 32 px. Con multiplicador 1,2 son hasta 308 tokens de imagen, más un presupuesto de 300 tokens de texto de entrada y 300 de salida. A USD 0,20 por millón de tokens de entrada y USD 1,20 de salida:

- Una consulta: (608 × 0,20 + 300 × 1,20) / 1.000.000 = aproximadamente USD 0,000482.
- 1.000 consultas: aproximadamente USD 0,48; 2 usuarios con 10 consultas diarias durante 30 días: aproximadamente USD 0,29.

Los precios y la disponibilidad deben comprobarse al activar el modelo. El presupuesto supone una única imagen reducida, sin historial ni herramientas adicionales, e incluye los tokens de razonamiento dentro del límite de salida. La demo actual cuesta cero en llamadas al proveedor.

Referencias: [modelo](https://developers.openai.com/api/docs/models/gpt-5.6-luna), [precios](https://developers.openai.com/api/docs/pricing), [cálculo de imágenes](https://developers.openai.com/api/docs/guides/images-vision).
