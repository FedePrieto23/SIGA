# SIGA

Para instalar desde el código y probar los tres proyectos con datos nuevos, seguí [Probar SIGA en Expo](#probar-siga-en-expo).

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

Para repetir las pruebas desde la carpeta de la solución, con Python y .NET 10. El script solicita la contraseña de demostración sin mostrarla. En una ejecución automatizada, pasala mediante la variable de entorno `SIGA_TEST_DEMO_PASSWORD`.

```powershell
dotnet build SIGA.slnx -m:1 -p:UseSharedCompilation=false
dotnet run --no-build --project tests/Siga.Checks
python tests/verify_http.py --api-separada
python tests/verify_http.py
```

## Ubicar un establecimiento y agregar sus potreros

1. Entrá con el administrador de demo. En **Agro Norte → Explorar**, abrí **Nuevo establecimiento** (o editá uno existente).
2. Completá la ubicación descriptiva. Para guardar un punto, ingresá la latitud y la longitud juntas o usá **Elegir en el mapa** y marcá el lugar. Podés cargar el mapa base si tenés Internet; si no, quedan la cuadrícula y los campos manuales. El punto es opcional.
3. Guardá y abrí **Mapa** en la navegación principal. El punto del establecimiento es independiente de los potreros y de sus límites.
4. Para dar de alta un potrero, abrí **La Esperanza** (o el establecimiento donde querés crearlo) y elegí **+ Nuevo potrero**. La acción solo está disponible con permiso de edición y mientras la empresa y el establecimiento estén activos.

Para el cierre y la defensa, consultá la [matriz de entrega](docs/entrega.md).

## Ubicar un potrero

Creá el potrero sin coordenadas y entrá a **Mapa**. Como administrador, elegí **Establecer ubicación**, marcá el punto en el mapa y guardá. Después, **Ubicar potrero** centra el mapa en el punto guardado. **Editar ubicación** permite moverlo y **Cancelar** conserva la ubicación anterior.

El [control de entrega](docs/entrega.md) detalla los ensayos en Windows y en iPhone. El [documento del obligatorio](docs/obligatorio.md) reúne los requisitos, reglas y criterios de aceptación.

## Seguir una operación de Potreros en Visual Studio

1. `PotrerosController.cs` recibe la solicitud y obtiene el usuario de la sesión.
2. `IPotrerosService.cs` define las operaciones que usa el controlador. Su implementación está en `PotrerosService.cs`, como parte de `CatalogoService`, para reutilizar los permisos y la auditoría del catálogo.
3. `IPotrerosRepository.cs` define las consultas y el alta. `PotrerosRepository.cs` opera sobre los potreros con Entity Framework Core.
4. Al guardar, el servicio valida los permisos y la versión. El repositorio usa el mismo contexto que la auditoría para confirmar el cambio y su historial en una transacción.

## Probar SIGA en Expo

Desde una copia de la rama `avance/api-independiente`, abrí tres terminales de PowerShell en la carpeta que contiene `SIGA.slnx`. Necesitás el SDK de .NET 10 (la versión mínima está en `global.json`) y Node.js compatible con Expo SDK 58 (Node 22.13+ de la serie 22 o Node 24.3+ de la serie 24). Los servicios usan los puertos 5186, 5188 y 8081. Si tenés una instancia anterior de SIGA abierta, cerrala antes de empezar.

Para probar en un celular con Expo Go, usá la misma red Wi-Fi que la PC, ejecutá `ipconfig` y reemplazá `192.168.1.20` por la IPv4 de tu PC. Para probar en el navegador de la misma PC, usá las alternativas **Expo web** indicadas abajo.

**Terminal 1 · API independiente** (desde la raíz del repositorio)

```powershell
$baseDemo = "$PWD/.local/siga-demo-movil/siga.db"
dotnet run --project src/Siga.Api --launch-profile Siga.Api -- --Siga:DatabasePath "$baseDemo" --urls "http://127.0.0.1:5188;http://192.168.1.20:5188"
```

Para **Expo web en la misma PC**, usá este comando en la terminal 1 en lugar del anterior. El origen debe coincidir con la URL desde la que abras Expo.

```powershell
$baseDemo = "$PWD/.local/siga-demo-movil/siga.db"
$env:Siga__ExpoWebOrigin = "http://localhost:8081"
dotnet run --project src/Siga.Api --launch-profile Siga.Api -- --Siga:DatabasePath "$baseDemo" --urls "http://127.0.0.1:5188"
```

Esperá hasta que la API indique `Now listening on`. Dejala abierta.

**Terminal 2 · Web Blazor** (desde la raíz del repositorio)

```powershell
$baseDemo = "$PWD/.local/siga-demo-movil/siga.db"
dotnet run --project src/Siga.Web --launch-profile "SIGA con API" -- --Siga:DatabasePath "$baseDemo" --Siga:DemoData true
```

Cuando Blazor termine de arrancar y preparar las cuentas de demo, entrá en `http://127.0.0.1:5186` como `admin@siga.demo` con la contraseña de demostración que muestra la pantalla de ingreso. Abrí **Agro Norte → La Esperanza → Nuevo potrero** y guardá un nombre que puedas reconocer.

**Terminal 3 · Expo**

```powershell
cd src/Siga.Mobile
npm ci
$env:EXPO_PUBLIC_SIGA_API_URL = "http://192.168.1.20:5188"
npm start -- --lan
```

Escaneá el QR con Expo Go en Android o con la cámara en iPhone. Permití el acceso a la red local si el sistema lo pide. Ingresá como `tecnico@siga.demo` con la misma contraseña de demo y abrí **Agro Norte → La Esperanza**. El potrero creado en Blazor tiene que aparecer. Si lo cambiás en Blazor, tocá **Actualizar potreros** para consultar otra vez.

El desarrollo local usa HTTP en una red de confianza con cuentas de prueba. Para una instalación publicada, configurá la URL HTTPS de la API. Expo conserva la sesión nativa en SecureStore y la sesión web en el almacenamiento de la pestaña. La API usa ASP.NET Core Identity para validar el ingreso y aplica los mismos permisos de empresa y establecimiento que usa Blazor.

Para **Expo web en la misma PC**, usá estos comandos en la terminal 3 en lugar del arranque en red local.

```powershell
cd src/Siga.Mobile
npm ci
$env:EXPO_PUBLIC_SIGA_API_URL = "http://127.0.0.1:5188"
$env:CI = "1"
npm run web -- --localhost --port 8081
```

Abrí exactamente `http://localhost:8081`. Ese origen es el que autoriza la API en el perfil de desarrollo. `CI=1` permite iniciar Metro sin anunciarse en la red. Para esta prueba abrí la página a mano. Si Metro ofrece otro puerto, liberá el 8081 y reiniciá Expo para usar el mismo origen que la API.

### Pendiente de verificación en iPhone físico

1. Prepará la API, Blazor y Expo con la base de demo como se indica arriba. Como administrador, elegí **Agro Norte → La Esperanza → Potrero 1 → Recorrer sus campañas** y abrí una campaña si todavía no hay ninguna.
2. En el iPhone, iniciá sesión como técnico con Expo Go, entrá al potrero y tocá **Preparar** en la campaña abierta. Permití acceso a cámara y ubicación. Antes de cortar la conexión, comprobá que la pantalla de observación esté abierta.
3. Cortá Wi-Fi y datos móviles. Escribí una descripción reconocible, sacá una foto, usá **Usar mi ubicación** y tocá **Guardar observación**. Confirmá que aparece como pendiente con foto y coordenadas. Cerrá Expo Go por completo y reabrí el proyecto. Si Expo Go necesita descargar el código de Metro para arrancar, levantá el proyecto con red, mantené la API detenida durante la reapertura o usá una compilación instalada para ensayar el arranque completamente offline.
4. Verificá que el pendiente siga visible. Restablecé la conexión con la API. Si es necesario iniciá sesión con la misma cuenta y tocá **Sincronizar ahora**. Abrí el cuaderno de la campaña en Blazor y verificá una sola observación, su foto y el punto GPS. Otra sincronización debe dejar la misma cantidad.

Expo guarda la campaña preparada y cada observación por servidor y cuenta. El acceso nativo se conserva en SecureStore y la demo web usa el almacenamiento de sesión del navegador. Para pruebas web podés adjuntar una imagen desde un archivo y autorizar la geolocalización en localhost. En el celular se usa la cámara. La imagen se adjunta en JPEG de hasta 1280 px para acotar el almacenamiento local.

**Repetir una jornada offline.** En la ficha de Agro Norte, entrá a **Administrar personas y accesos → Agregar persona**. Creá una cuenta ficticia con rol **Operario**, acceso activo y **La Esperanza** marcada. Después, dentro del cuaderno de una campaña abierta, usá **Planificar tarea** y seleccioná esa cuenta en **Cuenta que podrá registrar las jornadas**. En Expo, con esa cuenta y conexión, prepará la campaña. Cortá la conexión, elegí **Registrar jornada**, describí el trabajo y guardalo. Al volver a conectar, verificá en Blazor una jornada bajo esa tarea. Para ingresar otra jornada de la misma tarea, tocá **Actualizar tareas** y descargá su nueva versión.

**Repetir un conflicto de jornada.** Prepará en Expo una campaña que tenga una tarea asignada a tu cuenta de prueba. Con la API inaccesible desde Expo, guardá una jornada. Desde Blazor, cambiá la descripción de la tarea y mantenela asignada y vigente. Al reconectar Expo, la jornada queda **Para revisar**. Recargá, tocá **Consultar estado de la tarea**, compará el trabajo guardado con la descripción y el estado actuales y elegí **Confirmar reenvío**. Blazor debe mostrar una sola jornada. Si se pierde la respuesta, el reintento conserva el mismo identificador. Repetí con una tarea cancelada o reasignada. En esos casos Expo muestra el motivo y conserva la jornada en el dispositivo.

## Verificación desde una copia limpia

Se probó el 6 de diciembre de 2026 desde los archivos versionados de `0cd1eb1`, con `npm ci`, una base SQLite nueva y los tres servicios levantados desde sus fuentes. Se usaron los comandos equivalentes en Linux y Expo web servido por Metro en un navegador. Pasaron 84 pruebas de negocio, 109 HTTP con API separada y 108 con el perfil local.

### Verificado

| Consigna | Función | Resultado en la demo |
|---|---|---|
| Administrar el territorio desde la web y consultarlo desde el móvil | Blazor y Expo usan la API y la misma base | Blazor creó un operario, un potrero, una campaña y una tarea. Expo vio el potrero nuevo y solo mostró el establecimiento asignado al operario. |
| Registrar observaciones, fotos y ubicación sin red | Borrador local en Expo y evidencias en el cuaderno | Con la API inaccesible para Expo, se guardaron una foto adjunta y coordenadas de prueba. El borrador sobrevivió a la recarga y Blazor mostró una observación, una foto y el punto. |
| Registrar trabajo sobre tareas y sincronizar sin pérdida ni duplicados | Jornada offline y confirmación si cambió la tarea | El borrador sobrevivió a la recarga. Tras una corrección en Blazor, se confirmó desde Expo. Se perdió la respuesta de ese envío y el reintento dejó una sola jornada en el cuaderno. |

### Pendiente

- **iPhone físico.** Repetir la [prueba en el equipo](#pendiente-de-verificación-en-iphone-físico), con Expo Go, cámara, GPS y corte real de red.
- **Creación de tareas desde Expo.** El documento del cliente (`Obligatorio Andres (1).docx`) pide registrar tareas sin conexión. La prueba cubre jornadas de tareas asignadas y la planificación se hace en Blazor. Falta confirmar si Móviles exige también crear tareas nuevas en Expo.
- **IA.** Las capturas del formulario muestran las opciones. La respuesta final del equipo queda por confirmar.

## Dónde están las cosas

- `SIGA.slnx` abre la solución .NET en Visual Studio.
- `src/Siga.Web` contiene la aplicación Blazor.
- `src/Siga.Api` contiene la API, las reglas de negocio y las migraciones de EF Core.
- `src/Siga.Mobile` contiene la aplicación React Native con Expo.
- `tests/Siga.Checks` y `tests/verify_http.py` ejecutan comprobaciones con bases temporales.
- Los archivos `.cmd` de apertura, cierre y respaldo corresponden a una distribución que incluía `Aplicacion/`. Para una copia del repositorio, usá los comandos de este README.

## Base de datos
Se eligió SQLite para esta demostración para evitar una instalación adicional. SQL Server sigue siendo una alternativa para una etapa posterior; cambiar el proveedor requerirá sus migraciones y una migración de datos si ya hay información a conservar.

Las tablas se actualizan mediante migraciones de EF Core al iniciar. No se borra ni se recrea automáticamente la base existente. No se ofrecen acciones de borrado definitivo de registros agrícolas.

Las claves locales de sesión se guardan junto a la base. Los datos de demostración y claves no se incluyen en el paquete para compartir.

## Decisiones provisionales
Los administradores de empresa editan este catálogo y los demás roles consultan los establecimientos asignados. Se pide motivo en una corrección. No se reutilizan nombres de establecimientos o potreros inactivos dentro del mismo padre. Se inactivan primero los hijos activos antes de inactivar el padre.

Estas decisiones organizan la primera demostración y se pueden ajustar cuando el cliente precise sus reglas. No se impuso exclusividad de campañas ni estructura de cultivos simultáneos.

Administración y agronomía pueden gestionar campañas en sus establecimientos habilitados. Los demás roles consultan según sus asignaciones. Las fechas registran hechos ocurridos hasta hoy. Los nombres de campañas no se repiten dentro del mismo potrero, aunque estén cerradas. No se inactiva un potrero con campañas abiertas. Una campaña cerrada queda en consulta: falta acordar la reapertura y corrección de cierres con el cliente. Se adoptan kg totales como unidad explícita provisional, pendiente de confirmar; no se calculan rendimientos sobre toda el área del potrero ni se asignan superficies de cultivos simultáneos.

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
