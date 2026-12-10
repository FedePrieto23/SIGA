# SIGA en Render Free + Supabase Free

La demo local de Windows sigue usando SQLite. Para compartir desde distintas redes, el despliegue preparado usa PostgreSQL en Supabase y **un único servicio Web Free de Render**. Dentro del contenedor siguen ejecutándose los proyectos distintos `Siga.Api` (loopback, puerto 5188) y `Siga.Web` (puerto `PORT` de Render). YARP reenvía `/api/` a la API interna. Expo usa la URL HTTPS pública de Web como dirección de API.

## Antes de autorizar

- Render Free dispone de 750 horas de instancia por espacio de trabajo al mes y se suspende tras 15 minutos sin tráfico. Un arranque puede demorar cerca de un minuto. El sistema de archivos es efímero. [Render Free](https://render.com/docs/free)
- Supabase Free incluye 500 MB de base por proyecto y puede pausar proyectos con actividad insuficiente durante siete días. Las fotos y las claves de protección de sesión de SIGA quedan dentro de PostgreSQL. Espacio y tráfico deben respetar los límites gratuitos. [Supabase Free](https://supabase.com/kb/faqs/platform/free-postgres-for-side-projects)
- No se necesita mantener la PC encendida para Web, API y base de datos. Expo Go de desarrollo sigue necesitando Metro para cargar el código de una sesión nueva. Para defensa se puede levantar solo Expo y conectarlo a la API pública. Una instalación nativa independiente de Expo Go es otro paso.
- Esta preparación no crea cuentas ni servicios externos. Si algún proveedor exige tarjeta o un plan pago, detenerse antes de contratar.

## Pasos después de la aprobación del equipo

1. Iniciar sesión en [Supabase](https://supabase.com/dashboard) o crear la cuenta Free si se autoriza. Crear un **proyecto Free vacío** con nombre de demo, contraseña de base única y región disponible cercana. No restaurar la SQLite de Windows. Desactivar Data API si está habilitada, ya que SIGA usa Npgsql desde el servidor. Todas las tablas propias y claves se crean en el esquema `siga`, que no debe exponerse mediante Data API.

2. En Supabase, abrir **Connect → Session pooler** y copiar los datos de conexión (IPv4, puerto 5432). Usar la cadena Npgsql en formato clave-valor, con los datos reales del panel y SSL verificado. Descargar el certificado CA de Supabase si la cadena de confianza del contenedor no es suficiente. Cargarlo como archivo secreto `supabase-ca.crt` de Render y agregar `Root Certificate=/etc/secrets/supabase-ca.crt` a la cadena. [Conexión PostgreSQL](https://supabase.com/docs/guides/database/connecting-to-postgres)

   ```text
   Host=HOST_DEL_POOLER;Port=5432;Database=postgres;Username=USUARIO_DEL_POOLER;Password=CLAVE_PRIVADA;SSL Mode=VerifyFull;Maximum Pool Size=5;Timeout=15
   ```

   Las claves y la cadena se cargan como secretos en Render, fuera de Git y de Expo. Si la contraseña contiene caracteres de separación, citarla según el formato Npgsql. No usar el pooler en modo transaction para las migraciones.

3. Iniciar sesión en [Render](https://dashboard.render.com/) y autorizar acceso al repositorio privado `FedePrieto23/SIGA` si se aprueba. Elegir **New → Blueprint** y seleccionar la rama `avance/api-independiente` con `render.yaml`. Revisar que propone un solo servicio Web, runtime Docker y plan **Free**. El despliegue automático queda desactivado. Cargar los secretos siguientes y confirmar el costo USD 0 antes de crear:

   | Variable | Valor |
   | --- | --- |
   | `ConnectionStrings__SigaPostgres` | Cadena de la base vacía de Supabase |
   | `Siga__DemoAdminPassword` | Clave privada del administrador |
   | `Siga__DemoTecnicoPassword` | Clave privada del técnico |
   | `Siga__DemoSurPassword` | Clave privada de la otra empresa |

   Usar claves distintas de 16 caracteres o más con mayúsculas, minúsculas, números y símbolos. El contenedor aplica la migración inicial PostgreSQL y crea datos ficticios privados una sola vez. En los siguientes arranques conserva las cuentas y registros. La entrada pública usa HTTPS de Render, y la API interna escucha solo en loopback. `/healthz` sirve para comprobar que terminó el arranque.

4. Cuando Render muestre el servicio activo, abrir su enlace HTTPS. Federico entra con el administrador y Matías con el técnico. Crear una campaña y un potrero ficticio. Registrar una observación con foto y GPS. Desde otra red, la otra cuenta debe ver el potrero y abrir los mismos bytes de la foto. Reiniciar el servicio y efectuar un despliegue manual del mismo commit. Repetir la lectura. Cerrar los navegadores y Expo para dejar inactivo el servicio más de 15 minutos. Abrirlo nuevamente, esperar a que despierte y probar el ingreso y las consultas. Si Supabase está pausado, reactivarlo desde su panel Free.

5. En la demo de iPhone o Android, con Node y Expo instalados, arrancar solamente Metro contra la URL de Render:

   ```powershell
   cd .\src\Siga.Mobile
   $env:EXPO_PUBLIC_SIGA_API_URL = "https://TU-SERVICIO.onrender.com"
   npm.cmd start -- --lan
   ```

   La API y la base ya están fuera de la PC. No usar esa URL para recuperar pendientes que se guardaron con otra API. Expo conserva pendientes por servidor y cuenta.

## Migraciones y copia de seguridad

- SQLite mantiene sus cinco migraciones originales en `Data/Migrations` y su ubicación local. PostgreSQL tiene su contexto propio `PostgresDbContext` y migración inicial en `Data/MigrationsPostgres`. Al configurar `ConnectionStrings__SigaPostgres`, se usa ese proveedor y la historia de migraciones del esquema `siga`. No se convierte ni se borra automáticamente el archivo SQLite.
- Para generar migraciones futuras, usar `dotnet ef migrations add NOMBRE --context PostgresDbContext --project src/Siga.Api --startup-project src/Siga.Api --output-dir Data/MigrationsPostgres`. Para SQLite, seleccionar `ApplicationDbContext` y su carpeta original.
- Antes de un despliegue, realizar un respaldo local con `pg_dump` de PostgreSQL desde una PC de confianza. Usar credenciales por configuración local de PostgreSQL (por ejemplo, archivo de contraseña protegido) y verificación TLS. Guardar el resultado cifrado o en un lugar privado porque incluye fotos, cuentas y claves de sesión. Ensayar `pg_restore` en una base nueva aislada. El comando de respaldo SQLite sigue disponible para el archivo local y rechaza su uso en modo PostgreSQL.

## Estado del ensayo

La preparación se probó sin usar cuentas ni servicios externos, con PostgreSQL 17 local y copia ficticia. La migración inicial, los envíos simultáneos, el reinicio con otra carpeta de publicación y la restauración conservaron los datos y la huella de la foto. Se simuló el proxy HTTPS; el arranque local de ambos procesos demoró unos 4,4 segundos. Queda validar la construcción Docker en Render, la conexión TLS al pooler real de Supabase, el arranque tras suspensión y el recorrido desde dos redes reales. La aceptación física en Expo Go se hace desde los dispositivos del equipo.
