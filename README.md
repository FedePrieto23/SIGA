# SIGA

## Probar Blazor y la API independiente

1. Abrí `SIGA.slnx` en Visual Studio con el SDK .NET 10.
2. Seleccioná el perfil de solución **SIGA Web + API** y presioná **F5**.
3. Ingresá en `http://127.0.0.1:5186/Account/Login` con la cuenta de demostración indicada abajo. Al cambiar desde la versión anterior puede ser necesario iniciar sesión otra vez.
4. En **Tus empresas**, abrí una empresa. En otra pestaña del mismo navegador, abrí `http://127.0.0.1:5188/api/empresas` para consultar los datos desde la API con la misma sesión. Usá `127.0.0.1` en ambas pestañas.

También podés iniciar los proyectos desde la carpeta de la solución, cada comando en su propia terminal:

```powershell
dotnet run --project src/Siga.Api --launch-profile Siga.Api
```

```powershell
dotnet run --project src/Siga.Web --launch-profile "SIGA con API"
```

**Directorio de empresas.** En el perfil «SIGA con API», la página de inicio de Blazor consulta el perfil y las empresas con `HttpClient` en C#. La API identifica al usuario por su sesión. Para seguir el listado en Visual Studio, abrí `Home.razor`, `DirectorioClient.cs`, la acción `Empresas` de `CatalogoController.cs`, `IEmpresasService.cs`, `CatalogoService.cs`, `IEmpresasRepository.cs` y `EmpresasRepository.cs`. El repositorio usa EF Core para recuperar las pertenencias activas del usuario y ordenar las empresas por nombre. El formulario de alta conserva el envío con token antifalsificación y vuelve a consultar el listado al guardar.

Para probar el aislamiento de los datos de ejemplo, ingresá con `admin@siga.demo` y comprobá que figura Agro Norte. Abrí una ventana privada con `sur@siga.demo` y comprobá que figura Agro Sur. Al tocar **Explorar**, Blazor consulta la empresa y sus establecimientos por HTTP. La ficha permite crear y editar establecimientos, cambiar su estado y editar la empresa por la API, que valida permisos, versión y token antifalsificación. En el perfil local de un solo proceso se conservan las consultas directas. En **La Esperanza**, la ficha carga los potreros desde `GET /api/establecimientos/{id}/ficha`. El administrador puede crearlos, corregirlos e inactivarlos. El técnico puede consultar los del establecimiento asignado. Una modificación actualiza la ficha con los datos de la API y conserva los filtros y la vista elegida. El ingreso, las campañas y otras pantallas aún usan servicios locales. El proyecto React Native está en `src/Siga.Mobile` y consulta esa misma API.

En esta etapa local los dos procesos usan la misma base SQLite de la web y sus claves de sesión. La web prepara las cuentas de demostración en desarrollo. Para una instalación publicada habrá que configurar la base y la autenticación del entorno.

Para repetir las pruebas desde la carpeta de la solución, con Python y .NET 10:

```powershell
dotnet build SIGA.slnx
dotnet run --no-build --project tests/Siga.Checks
python tests/verify_http.py --api-separada
```

## Seguir una operación de Potreros en Visual Studio

1. `PotrerosController.cs` recibe la solicitud y obtiene el usuario de la sesión.
2. `IPotrerosService.cs` define las operaciones que usa el controlador. Su implementación está en `PotrerosService.cs`, como parte de `CatalogoService`, para reutilizar los permisos y la auditoría del catálogo.
3. `IPotrerosRepository.cs` define las consultas y el alta. `PotrerosRepository.cs` opera sobre los potreros con Entity Framework Core.
4. Al guardar, el servicio valida los permisos y la versión. El repositorio usa el mismo contexto que la auditoría para confirmar el cambio y su historial en una transacción.

## Probar SIGA en Expo

Usá Node.js 22.13+ (LTS 22) compatible con Expo SDK 58 y Expo Go para ese SDK. Para la prueba en el celular, conectalo a la misma red Wi-Fi que la PC. En PowerShell, corré `ipconfig` y anotá la IPv4 del adaptador activo. En el ejemplo la IPv4 es `192.168.1.20`; reemplazala por la tuya.

**Terminal 1 · API independiente** (desde la raíz del repositorio)

```powershell
$baseDemo = "$PWD/.local/siga-demo-movil/siga.db"
dotnet run --project src/Siga.Api --launch-profile Siga.Api -- --Siga:DatabasePath "$baseDemo" --urls "http://127.0.0.1:5188;http://192.168.1.20:5188"
```

**Terminal 2 · Web Blazor** (desde la raíz del repositorio)

```powershell
$baseDemo = "$PWD/.local/siga-demo-movil/siga.db"
dotnet run --project src/Siga.Web --launch-profile "SIGA con API" -- --Siga:DatabasePath "$baseDemo" --Siga:DemoData true
```

Entrá en `http://127.0.0.1:5186` como `admin@siga.demo` con contraseña `Siga.Demo2026!`. Abrí **Agro Norte → La Esperanza → Nuevo potrero** y guardá un nombre que puedas reconocer.

**Terminal 3 · Expo**

```powershell
cd src/Siga.Mobile
npm ci
$env:EXPO_PUBLIC_SIGA_API_URL = "http://192.168.1.20:5188"
npm start -- --lan
```

Escaneá el QR con Expo Go en Android o con la cámara en iPhone. Permití el acceso a la red local si el sistema lo pide. Ingresá como `tecnico@siga.demo` con la misma contraseña de demo y abrí **Agro Norte → La Esperanza**. El potrero creado en Blazor tiene que aparecer. Si lo cambiás en Blazor, tocá **Actualizar potreros** para consultar otra vez.

El desarrollo local usa HTTP en una red de confianza con cuentas de prueba. Para una instalación publicada, configurá la URL HTTPS de la API. La app conserva el token en memoria durante la sesión. La API usa ASP.NET Core Identity para validar el ingreso y aplica los mismos permisos de empresa y establecimiento que usa Blazor.

**Repetir el recorrido con Expo web.** En la terminal de la API, antes de iniciar, fijá `$env:Siga__ExpoWebOrigin = "http://localhost:8081"`. En la terminal de Expo configurá `$env:EXPO_PUBLIC_SIGA_API_URL = "http://127.0.0.1:5188"` y ejecutá `npm run web -- --port 8081`. Abrí exactamente `http://localhost:8081`. El origen adicional se habilita en desarrollo.

### Pendiente de verificación en iPhone físico

1. Prepará la API, Blazor y Expo con la base de demo como se indica arriba. Como administrador, elegí **Agro Norte → La Esperanza → Potrero 1 → Recorrer sus campañas** y abrí una campaña si todavía no hay ninguna.
2. En el iPhone, iniciá sesión como técnico con Expo Go, entrá al potrero y tocá **Preparar** en la campaña abierta. Permití acceso a cámara y ubicación. Antes de cortar la conexión, comprobá que la pantalla de observación esté abierta.
3. Cortá Wi-Fi y datos móviles. Escribí una descripción reconocible, sacá una foto, usá **Usar mi ubicación** y tocá **Guardar observación**. Confirmá que aparece como pendiente con foto y coordenadas. Cerrá Expo Go por completo y reabrí el proyecto. Si Expo Go necesita descargar el código de Metro para arrancar, levantá el proyecto con red, mantené la API detenida durante la reapertura o usá una compilación instalada para ensayar el arranque completamente offline.
4. Verificá que el pendiente siga visible. Restablecé la conexión con la API. Si es necesario iniciá sesión con la misma cuenta y tocá **Sincronizar ahora**. Abrí el cuaderno de la campaña en Blazor y verificá una sola observación, su foto y el punto GPS. Otra sincronización debe dejar la misma cantidad.

Expo guarda la campaña preparada y cada observación por servidor y cuenta. El acceso nativo se conserva en SecureStore y la demo web usa el almacenamiento de sesión del navegador. Para pruebas web podés adjuntar una imagen desde un archivo y autorizar la geolocalización en localhost. En el celular se usa la cámara. La imagen se adjunta en JPEG de hasta 1280 px para acotar el almacenamiento local.

**Alcance de Móviles.** La consigna del cliente (`Obligatorio Andres (1).docx`) pide observaciones, fotografías y tareas offline, y sincronización sin pérdidas ni duplicados. Ya se puede consultar territorio y registrar observaciones con evidencia en Expo. El cuaderno Blazor y la API comparten permisos y la misma base. Expo también guarda jornadas de tareas vigentes según rol. El trabajo queda pendiente de revisión si la tarea cambió o se cerró antes de sincronizar. La planificación de tareas se mantiene en Blazor. El formulario compartido muestra opciones de datos, dispositivo e IA, sin respuestas finales visibles. La elección de IA queda por confirmar.

**Repetir una jornada offline.** En Blazor, dentro del cuaderno de una campaña abierta, creá una tarea y asignala a la cuenta del operario. En Expo, con esa cuenta y conexión, prepará la campaña. Cortá la conexión, elegí **Registrar jornada**, describí el trabajo y guardalo. Al volver a conectar, verificá en Blazor una jornada bajo esa tarea. Para ingresar otra jornada de la misma tarea, tocá **Actualizar tareas** y descargá su nueva versión.

**Repetir un conflicto de jornada.** Prepará en Expo una campaña que tenga una tarea asignada a tu cuenta de prueba. Con la API inaccesible desde Expo, guardá una jornada. Desde Blazor, cambiá la descripción de la tarea y mantenela asignada y vigente. Al reconectar Expo, la jornada queda **Para revisar**. Recargá, tocá **Consultar estado de la tarea**, compará el trabajo guardado con la descripción y el estado actuales y elegí **Confirmar reenvío**. Blazor debe mostrar una sola jornada. Si se pierde la respuesta, el reintento conserva el mismo identificador. Repetí con una tarea cancelada o reasignada. En esos casos Expo muestra el motivo y conserva la jornada en el dispositivo.

## Notas de la primera versión local

### Abrir la copia compilada de esa versión
Hacé doble clic en **Abrir SIGA.cmd**. Se abre en el navegador de esta computadora.
La aplicación necesita el runtime ASP.NET Core 10, que ya está disponible en la computadora donde se preparó.

Cuenta principal: **admin@siga.demo**  
Contraseña de demostración: **Siga.Demo2026!**

También podés probar **tecnico@siga.demo** (consulta de un establecimiento asignado) y **sur@siga.demo** (otra empresa), con la misma contraseña de ejemplo.

Para cerrarla usá **Cerrar SIGA.cmd**. Cerrar la pestaña no apaga la aplicación.

## Qué funciona
- Ingreso con cuentas de demostración y cierre de sesión.
- Empresas, establecimientos y potreros: alta, consulta, edición, inactivación y reactivación.
- Superficie, ubicación, responsable de contacto y referencias de límites.
- Coordenadas de referencia opcionales y validadas.
- Permisos comprobados en el servidor, por empresa y establecimiento.
- Cambios con motivo, autor y valores anteriores recuperables.
- Rechazo de una edición cuando otra persona ya cambió el registro.
- Guardado real en SQLite, conservado entre reinicios.
- Campañas por potrero: apertura explícita, corrección con motivo y cierre con fecha y resultado.
- Producción total en kg al cerrar por cosecha; también se registra pérdida sin cosecha u otro motivo.
- Búsqueda de potreros por nombre o límites, y de campañas por nombre o cultivo, con filtro de abiertas/cerradas.

La versión es local y tiene datos ficticios identificados como ejemplo. Las cuentas no se crean públicamente. La administración de usuarios y asignaciones todavía se realiza con los datos iniciales de demostración.

## Qué queda pendiente
Eventos, fotos, tareas y jornadas, costos, evaluación de resultados, mapa, polígonos e integración móvil sin conexión todavía no están implementados. La referencia escrita de límites y las coordenadas de un punto no sustituyen el dibujo del potrero.

Este primer avance no es todavía la entrega final. Varias reglas agrícolas, los permisos finales y la fecha de entrega están pendientes de confirmar.

## Dónde están las cosas
- `SIGA.slnx`: solución para abrir en Visual Studio.
- `src/Siga.Web`: código de C# y componentes Blazor.
- `Aplicacion`: copia compilada para probar sin compilar el proyecto.
- `tests/Siga.Checks`: comprobaciones con una base temporal.
- `tests/verify_http.py`: comprobaciones del ingreso y las operaciones HTTP.
- `scripts`: apertura y cierre de la demostración.
- `Aplicacion/Data`: datos locales que crea la demostración al iniciarse. No se incluyen en el paquete inicial.

En la primera versión, la web y los controladores de API estaban en el mismo proyecto y comparten CatalogoService. Los componentes Blazor llaman al servicio en el servidor; los controladores exponen el mismo comportamiento por HTTP. Esto evita duplicar las reglas y mantiene pocos proyectos mientras se aprende el recorrido.

## Base de datos
Se eligió SQLite para esta demostración para evitar una instalación adicional. SQL Server sigue siendo una alternativa para una etapa posterior; cambiar el proveedor requerirá sus migraciones y una migración de datos si ya hay información a conservar.

Las tablas se actualizan mediante migraciones de EF Core al iniciar. No se borra ni se recrea automáticamente la base existente. No se ofrecen acciones de borrado definitivo de registros agrícolas.

Las claves locales de sesión se guardan junto a la base. Los datos de demostración y claves no se incluyen en el paquete para compartir.

## Pruebas verificadas
El 6 de noviembre de 2026 pasaron 52 comprobaciones de datos/reglas y 45 comprobaciones HTTP. Se probó también en el navegador la búsqueda de potreros, apertura con errores y datos válidos, cierre por pérdida, filtros de campañas y distribución móvil. La migración se comprobó además sobre una copia de la base local existente.

Para volver a ejecutar las comprobaciones de datos:

```powershell
dotnet run --project tests/Siga.Checks
```

Para las HTTP, con Python disponible y la compilación Debug creada:

```powershell
python tests/verify_http.py
```

Las comprobaciones usan bases temporales y no modifican los registros de la demostración. La comprobación manual del navegador agregó un potrero identificado como ejemplo en la base de desarrollo.

## Decisiones provisionales
Los administradores de empresa editan este catálogo y los demás roles consultan los establecimientos asignados. Se pide motivo en una corrección. No se reutilizan nombres de establecimientos o potreros inactivos dentro del mismo padre. Se inactivan primero los hijos activos antes de inactivar el padre.

Estas decisiones organizan la primera demostración y se pueden ajustar cuando el cliente precise sus reglas. No se impuso exclusividad de campañas ni estructura de cultivos simultáneos.

En campañas, por ahora edita el administrador de empresa; el resto consulta según sus asignaciones. Las fechas registran hechos ocurridos hasta hoy. Los nombres de campañas no se repiten dentro del mismo potrero, aunque estén cerradas. No se inactiva un potrero con campañas abiertas. Una campaña cerrada queda en consulta: falta acordar la reapertura y corrección de cierres con el cliente. Se adoptan kg totales como unidad explícita provisional, pendiente de confirmar; no se calculan rendimientos sobre toda el área del potrero ni se asignan superficies de cultivos simultáneos.

El nombre del responsable es un contacto descriptivo. No concede permisos: los permisos provienen de pertenencias y asignaciones de usuarios.

## Cómo seguir el código de campañas

1. `Models/Campana.cs` define los datos guardados, los formularios y sus validaciones. `DateOnly` representa una fecha sin hora y `decimal?` una cantidad que puede estar vacía.
2. `Components/Pages/Campanas.razor` muestra las campañas con `foreach`. Sus variables controlan la búsqueda, el filtro y el formulario abierto. Los métodos `Guardar` y `Cerrar` responden a los botones.
3. `Services/CampanasService.cs` comprueba permisos, fechas y versiones antes de guardar con Entity Framework. `partial` reparte la misma clase `CatalogoService` en dos archivos para ordenar su lectura.
4. `Data/ApplicationDbContext.cs` declara la tabla y `Data/Migrations` contiene el cambio que la agrega sin borrar los registros anteriores.
5. `wwwroot/campanas.css` determina la apariencia. Las comprobaciones de negocio siguen en C#, aunque alguien use la API sin pasar por el formulario.

El recorrido para explicar en la defensa es: **botón → método del componente → servicio → validaciones y guardado → lista actualizada**. El cierre y su historial se guardan juntos; si falla la operación, no queda un cierre parcial.

## Referencias de implementación
La autenticación usa ASP.NET Core Identity y los datos usan Entity Framework Core.
Documentación oficial consultada: [Blazor y autenticación](https://learn.microsoft.com/en-us/aspnet/core/blazor/security/?view=aspnetcore-10.0), [contextos de EF Core](https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/), [control de concurrencia](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) y [proveedor SQLite](https://learn.microsoft.com/en-us/ef/core/providers/sqlite/).


## Diseño del 4 de noviembre de 2026
La interfaz adopta una estética de cuaderno de campo, con navegación superior, colores de tierra e ilustración de surcos. Los potreros se seleccionan desde un esquema para consultar una ficha lateral, y la vista de lista continúa disponible. El esquema no tiene escala ni representa límites geográficos reales.
