# SIGA en Render Free + Supabase Free

La demo local de Windows sigue usando SQLite. Para compartir desde distintas redes, el despliegue de presentación usa PostgreSQL en Supabase y **un único servicio Web Free de Render**. Dentro del contenedor siguen ejecutándose los proyectos distintos `Siga.Api` (loopback, puerto 5188) y `Siga.Web` (puerto `PORT` de Render). YARP reenvía `/api/` a la API interna. Expo usa la URL HTTPS pública de Web como dirección de API.

**Demo online:** https://siga-demo-k3tn.onrender.com/ · [Estado](https://siga-demo-k3tn.onrender.com/healthz).

## Condiciones del servicio gratuito

- Render Free dispone de 750 horas de instancia por espacio de trabajo al mes y se suspende tras 15 minutos sin tráfico. Un arranque puede demorar cerca de un minuto. El sistema de archivos es efímero. [Render Free](https://render.com/docs/free)
- Supabase Free incluye 500 MB de base por proyecto y puede pausar proyectos con actividad insuficiente durante siete días. Las fotos y las claves de protección de sesión de SIGA quedan dentro de PostgreSQL. Espacio y tráfico deben respetar los límites gratuitos. [Supabase Free](https://supabase.com/kb/faqs/platform/free-postgres-for-side-projects)
- No se necesita mantener la PC encendida para Web, API y base de datos. Expo Go de desarrollo sigue necesitando Metro para cargar el código de una sesión nueva. Para defensa se puede levantar solo Expo y conectarlo a la API pública. Una instalación nativa independiente de Expo Go es otro paso.
- El entorno de presentación existente usa los planes gratuitos. Si algún proveedor exige tarjeta o un plan pago, detenerse antes de contratar.

## Configuración realizada y referencia para una nueva demo aislada

Para la presentación existente no repetir los pasos de alta: usar el mismo servicio y la misma base.

1. Iniciar sesión en [Supabase](https://supabase.com/dashboard) o crear la cuenta Free si se autoriza. Crear un **proyecto Free vacío** con nombre de demo, contraseña de base única y, si está disponible sin costo, región US East cercana a Virginia (Render). No restaurar la SQLite de Windows. Desactivar Data API si está habilitada, ya que SIGA usa Npgsql desde el servidor. Todas las tablas propias y claves se crean en el esquema `siga`, que no debe exponerse mediante Data API.

2. En Supabase, abrir **Connect → Session pooler** y copiar los datos de conexión (IPv4, puerto 5432). Usar la cadena Npgsql en formato clave-valor, con los datos reales del panel y SSL verificado. Descargar el certificado CA de Supabase si la cadena de confianza del contenedor no es suficiente. Cargarlo como archivo secreto `supabase-ca.crt` de Render y configurar `PGSSLROOTCERT=/etc/secrets/supabase-ca.crt` en Environment (alternativamente, añadir `Root Certificate=/etc/secrets/supabase-ca.crt` a la cadena). Se mantiene `SSL Mode=VerifyFull`. [Conexión PostgreSQL](https://supabase.com/docs/guides/database/connecting-to-postgres)

   ```text
   Host=HOST_DEL_POOLER;Port=5432;Database=postgres;Username=USUARIO_DEL_POOLER;Password=CLAVE_PRIVADA;SSL Mode=VerifyFull;Maximum Pool Size=5;Timeout=15
   ```

   Las claves y la cadena se cargan como secretos en Render, fuera de Git y de Expo. Si la contraseña contiene caracteres de separación, citarla según el formato Npgsql. No usar el pooler en modo transaction para las migraciones.

3. Iniciar sesión en [Render](https://dashboard.render.com/) y autorizar acceso al repositorio privado `FedePrieto23/SIGA` si se aprueba. Elegir **New → Blueprint** y seleccionar la rama `avance/api-independiente` con `render.yaml`. Revisar que propone un solo servicio Web, runtime Docker y plan **Free**. El despliegue automático queda desactivado. Cargar los secretos siguientes y confirmar el costo USD 0 antes de crear:

   | Variable | Valor |
   | --- | --- |
   | `ConnectionStrings__SigaPostgres` | Cadena de la base vacía de Supabase |
   | `Siga__DemoAdminPassword` | Clave de `admin@siga.example` |
   | `Siga__DemoTecnicoPassword` | Clave de `tecnico@siga.example` |
   | `Siga__DemoSurPassword` | Clave de `sur@siga.example` |
   | `Siga__DemoOperarioPassword` | Clave de `operario@siga.example` |

   Usar cuatro claves distintas de 16 caracteres o más con mayúsculas, minúsculas, números y símbolos, generadas y guardadas por el equipo de forma privada. No pegarlas en el chat. El contenedor se ejecuta en **Production**, exige `SSL Mode=VerifyFull`, aplica la migración inicial PostgreSQL y crea datos ficticios privados una sola vez. El operario y el técnico tienen acceso a La Esperanza. La web no publica las contraseñas ni muestra las cuentas locales `@siga.demo`. En una base con datos previos, el arranque online exige la marca de esta demo ficticia; no restaura ni adopta una base de trabajo. En los siguientes arranques conserva las cuentas y registros. La entrada pública usa HTTPS de Render, y la API interna escucha solo en loopback. `/healthz` sirve para comprobar que terminó el arranque.

4. Cuando Render muestre el servicio activo, abrir su enlace HTTPS. Federico entra con `admin@siga.example` en Web y Matías con `operario@siga.example` en Expo Go. Crear una campaña abierta en Potrero 1 y asignar una tarea al operario desde Planificar tarea. Con el celular en una red diferente de la sesión web, abrir Mis tareas y registrar una observación de demo con una imagen ficticia y una ubicación de prueba o autorizada (nunca una dirección privada). Confirmar en el Cuaderno una sola observación y abrir su foto original. Reiniciar el servicio y efectuar un despliegue manual del mismo commit. Repetir la lectura. Cerrar los navegadores y Expo para dejar inactivo el servicio más de 15 minutos. Abrirlo nuevamente, esperar a que despierte y probar el ingreso y las consultas. Si Supabase está pausado, reactivarlo desde su panel Free.

5. En la demo de iPhone o Android, con Node y Expo instalados, arrancar solamente Metro contra la URL de Render:

   ```powershell
   cd .\src\Siga.Mobile
   $env:EXPO_PUBLIC_SIGA_API_URL = "https://siga-demo-k3tn.onrender.com"
   npm.cmd ci
   npm.cmd start -- --lan
   ```

   Escanear el QR con el teléfono en la Wi-Fi de la laptop para cargar Expo Go. Para ensayar redes distintas, una vez cargada la app se puede pasar a datos móviles y consultar la API pública. Si el teléfono necesita volver a cargar el bundle desde otra red, Metro debe estar accesible (un túnel de Expo es opcional, solo si está disponible sin costo). La API y la base ya están fuera de la PC. No usar esa URL para recuperar pendientes que se guardaron con otra API. Expo conserva pendientes por servidor y cuenta.

## Activar Gemini después de comprobar el arranque

La demo funciona sin Gemini. En [Google AI Studio](https://aistudio.google.com/api-keys),
el titular verifica el proyecto gratuito dedicado, sin facturación vinculada,
prepagos ni tarjeta, y el cupo de `gemini-3.5-flash-lite`. Si no tiene acceso
gratuito, mantener apagado el modelo. No crear una cuenta paga para recuperar cupo.

En **Render → servicio siga-demo → Environment**, añadir estas variables solo
después de confirmar ese nivel. No introducir claves en Git, Expo o mensajes.

| Variable | Valor |
| --- | --- |
| `Siga__Gemini__DemoHabilitada` | `true` |
| `Siga__Gemini__NivelGratuitoConfirmado` | `true` |
| `Siga__Gemini__DemoOnlineFicticiaConfirmada` | `true` |
| `Siga__Gemini__ApiKey` | Clave privada del proyecto gratuito, introducida por el titular |

Reiniciar el mismo servicio. La API exige Production + Render + demo privada +
PostgreSQL, además de estas confirmaciones. La clave se excluye del proceso Web
y no llega al navegador. Se conservan el vocabulario acotado, el límite de
llamadas, la foto sintética autorizada y la búsqueda por reglas. No se envían
registros reales, coordenadas ni fotos de usuarios a Google. En el chat marcar
**Consulta ficticia · usar Gemini** y probar «¿Qué observaciones hubo ayer
entre las 14 y las 16 en el Potrero 1?», con una observación de ese intervalo.
Debe aparecer **Interpretación: Gemini · resultados verificados por SIGA**.
Si aparece Búsqueda por reglas, no considerar la llamada real confirmada.

## PR y cambio de rama sin recrear el servicio

Solo después de aceptar la demo online con las dos redes y el reinicio,
preparar un PR hacia `main` con el enlace HTTPS real en README. No fusionar
sin revisión del equipo. Antes de cambiar la rama declarada en `render.yaml`,
desactivar la sincronización automática del Blueprint para que no despliegue
anticipadamente la rama principal anterior. Tras el merge, ajustar la rama
del Blueprint y del servicio **existentes** a `main` y sincronizar/desplegar
manualmente verificando el nombre, el ID de servicio, la misma URL y el mismo
secreto PostgreSQL. No crear otro Blueprint, servicio ni base. Confirmar en
GitHub que `main` es la rama predeterminada, y repetir ingreso y lectura de
la observación desde ambos clientes. [Referencia Blueprint](https://render.com/docs/blueprint-spec).

## Migraciones y copia de seguridad

- SQLite mantiene sus cinco migraciones originales en `Data/Migrations` y su ubicación local. PostgreSQL tiene su contexto propio `PostgresDbContext` y migración inicial en `Data/MigrationsPostgres`. Al configurar `ConnectionStrings__SigaPostgres`, se usa ese proveedor y la historia de migraciones del esquema `siga`. No se convierte ni se borra automáticamente el archivo SQLite.
- Para generar migraciones futuras, usar `dotnet ef migrations add NOMBRE --context PostgresDbContext --project src/Siga.Api --startup-project src/Siga.Api --output-dir Data/MigrationsPostgres`. Para SQLite, seleccionar `ApplicationDbContext` y su carpeta original.
- Antes de un despliegue, realizar un respaldo local con `pg_dump` de PostgreSQL desde una PC de confianza. Usar credenciales por configuración local de PostgreSQL (por ejemplo, archivo de contraseña protegido) y verificación TLS. Guardar el resultado cifrado o en un lugar privado porque incluye fotos, cuentas y claves de sesión. Ensayar `pg_restore` en una base nueva aislada. El comando de respaldo SQLite sigue disponible para el archivo local y rechaza su uso en modo PostgreSQL.

## Estado del ensayo

La preparación se probó sin usar cuentas ni servicios externos, con PostgreSQL 17 local y copia ficticia. En esta tanda, `tests/verify_render_preflight.py` ejecutó los proyectos Release y `start-render.sh` en Production, sobre PostgreSQL con TLS verificado y un proxy HTTPS local. Se validaron cuentas privadas, rechazo de cuentas locales, de claves repetidas y de TLS sin verificación, tarea, foto y GPS únicos, reinicio con sesiones conservadas, integración Gemini simulada en Production y respaldo por reglas ante falta de clave, confirmaciones, cupo o respuesta. Con SDK 10.0.405 se restauró en modo bloqueado como el Dockerfile y se publicaron ambos proyectos. Pasaron 89 comprobaciones de negocio, 158 HTTP locales, 159 con API separada, 157 HTTP con PostgreSQL y API separada, y la regresión de Gemini local en web y Expo. No hubo llamadas externas. La migración inicial, los envíos simultáneos, el reinicio con otra carpeta de publicación y la restauración conservaron los datos y la huella de la foto. Se simuló el proxy HTTPS; el arranque local de ambos procesos demoró unos 4,4 segundos. La comprobación local pertenece a la preparación previa al despliegue.

### Verificación online del 13/12/2026 (Uruguay)

- Render Free publicó Web y API en el mismo contenedor, commit de aplicación `61d8c99`. `GET /healthz` devolvió `{"estado":"listo"}` y la ruta protegida `/api/empresas` devolvió 401 sin sesión.
- PostgreSQL de Supabase respondió con TLS `VerifyFull` y la CA oficial cargada como archivo en Render. Se ejecutaron las migraciones EF y se crearon las cuentas de la demo. El primer fallo de restauración Docker se corrigió copiando las fuentes Razor antes de restaurar en modo bloqueado.
- Web: sesión de administrador confirmada. Expo Go: el equipo informó acceso desde el iPhone. Se planificó la tarea `Recorrida de prueba online` para el operario (17:10:10); el Cuaderno mostró una sola jornada registrada por `operario@siga.example`, recibida a las 17:16:34. El equipo indicó que realizó la prueba siguiendo los pasos con datos móviles; no se midió de forma independiente la red del teléfono.
- Se recuperó una observación del técnico, registrada a las 16:26:09, con foto visible (1280 × 960) y detalles de ubicación, después del nuevo despliegue de las 17:00. Se conservó la base y la URL. No se enviaron las fotos de usuarios a Google.
- El panel de Google AI Studio mostró nivel gratuito para Gemini 3.5 Flash Lite (15 RPM, 500 RPD en esa fecha). La clave se guardó solo en Render. Con la casilla de consulta ficticia activa se probó «¿Qué observaciones hubo hoy entre las 14 y las 16 en el Potrero 1?» y el chat mostró `Interpretación: Gemini · resultados verificados por SIGA`. Una frase fuera del vocabulario permitido devolvió la búsqueda por reglas, como se esperaba.
- Pendientes: comprobar de manera controlada suspensión por inactividad y reactivación, recorrer la demo en el Android de Matías si corresponde y aprobar el PR. Tras fusionar, cambiar la rama del servicio y Blueprint existentes a `main`, sin recrear la base ni el servicio. Los ensayos offline y de teclado físico siguen documentados en el control de entrega; no se da por verificado un escenario que no se haya ejecutado en esta tanda.
