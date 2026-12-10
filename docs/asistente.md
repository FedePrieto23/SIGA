# Chat de SIGA

El botón **Chat SIGA** abre un panel lateral en Blazor y una pantalla de chat en Expo. Ambos consultan la misma API autenticada y las mismas reglas de acceso del directorio y el cuaderno. El chat interpreta consultas con reglas de búsqueda, sin llamar a un proveedor externo. Es de lectura.

- **¿Qué tareas me quedan?** / **¿Me llegó alguna tarea nueva?** Administración y agronomía consultan tareas vigentes que pueden gestionar. Operarios y contratistas consultan las asignadas a su cuenta.
- **¿Te llegó la observación prueba ofline?** Busca por palabras de la descripción, sin distinguir mayúsculas ni tildes y tolerando errores de un carácter en palabras de al menos cuatro letras. Si encuentra más de un registro, pide elegir cuál mediante sus fuentes. Muestra potrero, campaña, fecha y hora de ocurrencia (**Registrada**) y confirmación del servidor (**Recibida por SIGA**) en Uruguay. Una coincidencia por descripción no confirma un envío concreto.
- **¿Qué observaciones te llegaron en estos minutos?** Consulta los últimos 15 minutos según recepción en el servidor, en todos los potreros autorizados, salvo que se elija restringir la búsqueda. Las observaciones registradas antes pero recibidas ahora también aparecen. Si preguntás «hace 5 minutos», se usan exactamente los últimos 5 minutos; «recién» conserva 15. El intervalo explícito admitido es de 1 a 1440 minutos.
- **¿Qué observaciones hay en este potrero?** Usa el contexto de la campaña o el potrero seleccionado.
- Si hay borradores coincidentes en el dispositivo, el chat los muestra en otra sección. Envía únicamente sus identificadores para comprobar recepciones propias. La cola solo se elimina mediante el mecanismo de sincronización después de recibir un identificador de registro confirmado. La consulta no modifica la cola. En web se lee la cola de campo del navegador y en Expo la de ese servidor y cuenta.

Se muestran hasta 20 fuentes por respuesta. El enlace web lleva a la observación exacta dentro del cuaderno en la misma pestaña. El chat conserva hasta 30 mensajes y su estado durante la navegación (sessionStorage por cuenta en Blazor y memoria de la sesión en Expo). Al salir de SIGA se limpia el historial del chat sin borrar pendientes de campo.

## Privacidad

Las preguntas se envían como JSON en el cuerpo de POST /api/chat/consulta. La sesión web requiere el token antifalsificación y Expo utiliza Bearer. GET para esa ruta se rechaza. La API y el proxy no registran cuerpos de consulta ni de respuesta. Se comprobaron los logs locales con textos de prueba. El despliegue externo aún requiere verificar los registros del proveedor.

## Visión de fotos

**Análisis de fotos no disponible.** La búsqueda de observaciones funciona con datos reales y sin consumo de tokens; las fotografías adjuntas se pueden abrir desde el cuaderno. No se incorporó un proveedor externo de análisis visual.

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
La búsqueda por reglas sigue activa sin servicios de IA. Para una futura prueba,
el intérprete deberá tener un contrato de intención acotado, validado por
SIGA; nunca recibirá acceso a la base, dará confirmaciones ni modificará
registros. Cualquier transferencia de datos reales requiere aprobación previa.
