# SIGA — Sistema de Información y Gestión Agrícola

Obligatorio de Diseño y Desarrollo de Aplicaciones y Dispositivos Móviles.
Contiene tres proyectos: **Siga.Web** (Blazor/Razor), **Siga.Api**
(ASP.NET Core y Entity Framework Core) y **Siga.Mobile** (React Native con
Expo). La web utiliza la API y los mismos servicios de negocio; Expo
consulta la API. La demo local comparte una base SQLite.

**[Abrir la demo online de SIGA](https://siga-demo-k3tn.onrender.com/)**
(Web y API HTTPS, PostgreSQL en Supabase). Las contraseñas de presentación
se entregan de forma privada. La instalación local sigue disponible.

## Requisitos para la entrega local

- Windows con PowerShell, SDK de .NET 10 según `global.json` y Node.js 24 con npm.
- Visual Studio con la carga de trabajo de ASP.NET y desarrollo web, opcional
  para ejecutar, recomendado para abrir `SIGA.slnx` y revisar el código.
- Internet para restaurar NuGet, instalar dependencias npm y usar el mapa en
  línea. Expo Go compatible con Expo SDK 58 para probar en el celular.
- Puertos 5186 (Web), 5188 (API) y 8081 (Expo) libres; computadora y teléfono en
  la misma Wi-Fi.

## Arrancar Web + API + Expo con un comando

1. Extraé el ZIP en una carpeta nueva. Abrí PowerShell en la raíz, donde está
   `SIGA.slnx`. Cerrá las ejecuciones anteriores de SIGA, si las hay.
2. Ejecutá:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Iniciar-SIGA.ps1
   ```

3. Elegí la red que comparte el celular si hay varias. El script restaura
   dependencias, inicia API y Web, abre el navegador y abre Expo en su propia
   terminal. En **SIGA - Expo (QR)**, escaneá el QR con la cámara del iPhone
   o con Expo Go en Android. Abrí el enlace en Expo Go. No cierres las
   terminales mientras probás.

Web: `http://127.0.0.1:5186`. La terminal muestra la dirección de API que usa
Expo (IPv4 de esa PC, puerto 5188). No hace falta editar la IP en el código.
La base de demo se crea en `.local/siga-demo-movil/siga.db` en el primer
arranque y se reutiliza en los siguientes. El ZIP no incluye bases, claves
privadas ni dependencias instaladas. Para detener SIGA, usá Ctrl+C en cada
terminal. No mezcles F5 de Visual Studio con el lanzador en los mismos puertos.

### Cuentas ficticias

| Correo | Rol en la demo |
| --- | --- |
| `admin@siga.demo` | Administrador de plataforma / Agro Norte |
| `tecnico@siga.demo` | Técnico de Agro Norte con alcance asignado |
| `sur@siga.demo` | Administrador de la otra empresa |

La contraseña común de estas cuentas ficticias aparece en **Cuentas para
probar la demostración** en la pantalla de ingreso web. Son cuentas de
desarrollo local, no credenciales para un servicio público. Para ensayar
como operario, creá una cuenta ficticia en **Administrar personas y accesos**
y asignale el establecimiento La Esperanza.

## Recorrido corto de prueba

1. En Web, ingresá como administrador, abrí Agro Norte → La Esperanza →
   Potrero 1 → Recorrer sus campañas. Creá una campaña abierta si hace falta.
2. En el Cuaderno, registrá una observación y planificá una tarea. Elegí la
   cuenta operario que podrá registrar las jornadas.
3. En Expo, ingresá como operario. Abrí **Tareas** desde Inicio y **Ver tarea**.
   Prepará la campaña, registrá una jornada y una observación ficticia con
   foto y ubicación. Si ensayás offline, restaurá la misma URL de la API y
   comprobá que cada pendiente se confirme una sola vez.
4. En el Cuaderno web, revisá Observaciones, Tareas y jornadas y Costos (según
   permisos). Las fechas de ocurrencia/registro y de recepción se distinguen
   de la fecha prevista y la fecha de ejecución, en horario de Uruguay.
   Verificá que la foto y los registros sean los mismos en los dos clientes.

## Chat SIGA y Gemini opcional

SIGA funciona **sin clave de IA**: el chat usa búsqueda por reglas, consulta
los datos autorizados y conserva sus enlaces. Gemini es una demo adicional,
apagada por defecto. No se necesita para instalar, ejecutar ni defender el
recorrido principal. Para probarla, seguí [la guía de activación con proyecto
gratuito y base ficticia separada](docs/asistente.md#activar-para-una-prueba-real-exclusivamente-gratis-pendiente).
En la demo local, la clave se ingresa en la terminal de la API; en la demo
online está configurada exclusivamente en los secretos del servidor. En ambos
casos permanece fuera de Git, Expo y la entrega. No uses datos reales ni
actives facturación.

## Documentación

- [Documento del obligatorio](docs/obligatorio.md): alcance, actores y
  criterios de aceptación.
- [Control de entrega](docs/entrega.md): evidencia y pendientes de prueba.
- [Chat SIGA](docs/asistente.md): consultas y demo opcional.
- [Ensayo HTTPS](docs/demo-compartida.md) y [plan Render + Supabase](docs/render-supabase.md):
  despliegue y comprobaciones online; la instalación local no depende del hosting.
- Las dudas de alcance sobre la respuesta final del formulario de Móviles
  (IA y alta de tareas nuevas desde el celular) se mantienen señaladas en
  el documento del obligatorio. No se añaden funciones por suposición.

### Respaldo manual con tres terminales

Desde la carpeta extraída que contiene `SIGA.slnx`, abrí tres terminales PowerShell. Para probar en iPhone, ejecutá `ipconfig` e ingresá la IPv4 de tu PC cuando se solicite. Usá casos ficticios en la base de demo.

1. **API.** Ejecutá el comando y esperá a que escuche en el puerto 5188.

   ```powershell
   $baseDemo = "$PWD/.local/siga-demo-movil/siga.db"
   $ip = Read-Host 'IPv4 de la PC'
   dotnet run --project src/Siga.Api --launch-profile Siga.Api -- --Siga:DatabasePath "$baseDemo" --urls "http://127.0.0.1:5188;http://${ip}:5188"
   ```

2. **Blazor.** En otra terminal usá la misma ruta de base. Abrí `http://127.0.0.1:5186` e ingresá como `admin@siga.demo` con la contraseña de demo que aparece en el ingreso. Para trabajar solo con Web y API desde Visual Studio también podés abrir el perfil de solución **SIGA Web + API**.

   ```powershell
   $baseDemo = "$PWD/.local/siga-demo-movil/siga.db"
   dotnet run --project src/Siga.Web --launch-profile "SIGA con API" -- --Siga:DatabasePath "$baseDemo" --Siga:DemoData true
   ```

3. **Expo en iPhone.** Usá la IPv4 del paso 1 y abrí el QR con la cámara del teléfono.

   ```powershell
   cd src/Siga.Mobile
   npm.cmd ci
   $ip = Read-Host 'Misma IPv4 de la PC'
   $env:EXPO_PUBLIC_SIGA_API_URL = "http://${ip}:5188"
   npm.cmd start -- --lan --port 8081
   ```

### Expo web en la misma PC

Antes de arrancar la API, configurá `$env:Siga__ExpoWebOrigin = "http://localhost:8081"` y usá solo `--urls "http://127.0.0.1:5188"` en el paso 1. En la terminal de Expo ejecutá lo siguiente y abrí exactamente `http://localhost:8081`.

```powershell
cd src/Siga.Mobile
npm.cmd ci
$env:EXPO_PUBLIC_SIGA_API_URL = "http://127.0.0.1:5188"
$env:CI = "1"
npm.cmd run web -- --localhost --port 8081
```


## Pruebas locales

```powershell
dotnet build SIGA.slnx -m:1 -p:UseSharedCompilation=false
dotnet run --no-build --project tests/Siga.Checks
python tests/verify_http.py --api-separada
python tests/verify_http.py
```

Las pruebas HTTP usan bases temporales y piden la contraseña de demo. Para automatizarlas, configurá `SIGA_TEST_DEMO_PASSWORD`.

Para la regresión de **Guardar jornada** con el campo de texto enfocado, cerrá las ejecuciones
anteriores: la prueba usa los puertos locales 5237, 5238 y 5239 y crea su propia base temporal.
Después de compilar en Debug, desde PowerShell:

```powershell
python -m pip install playwright
python -m playwright install chromium
$env:EXPO_PUBLIC_SIGA_API_URL = "http://127.0.0.1:5238"
Push-Location src/Siga.Mobile
npx expo export --platform web
Pop-Location
python tests/verify_jornada_browser.py
Remove-Item Env:EXPO_PUBLIC_SIGA_API_URL
```

La prueba apaga únicamente la API que inició ella misma, guarda con un clic mientras
el campo está enfocado, lee el pendiente de almacenamiento local, recarga y reinicia
la API para comprobar una sola jornada en el cuaderno. También prueba dos tareas y una
jornada desde Campo, la recuperación de un recibo incompleto y la tarea/aviso de
Cuaderno en dos cuentas de Expo web. El iPhone físico se verifica por separado.

Con los mismos requisitos de Playwright y la compilación en Debug, ejecutá
`python tests/verify_cuaderno_browser.py` para verificar las secciones, filtros,
horas de Uruguay, costos, permisos y enlaces del chat. Esta prueba crea su propia
base temporal en los puertos 5237 y 5238; no necesita iniciar Expo.

Con los mismos requisitos, `python tests/verify_gemini_demo.py` comprueba la demo IA con transporte simulado (no requiere clave ni consumo). Los pasos para una prueba real exclusivamente gratis están en [la guía del chat](docs/asistente.md#activar-para-una-prueba-real-exclusivamente-gratis-pendiente).

Para la ayuda de uso y el resumen contextual: `python tests/verify_chat_ayuda.py` con las mismas dependencias y Expo web exportado; no requiere clave real.

Para comprobar la edición de potreros, las tarjetas de observación y el panel
de chat en pantallas angostas o bajas, ejecutá `python tests/verify_web_pulido.py`
después de compilar y preparar Playwright. Usa una base temporal y los mismos
puertos locales de la prueba del Cuaderno; no necesita clave ni Expo.

## Demostración online

- Web: https://siga-demo-k3tn.onrender.com/
- API: misma dirección HTTPS, con rutas `/api/`.
- [Comprobación de arranque](https://siga-demo-k3tn.onrender.com/healthz).
- Un servicio Render Free ejecuta Web y API y los conecta con PostgreSQL en
  Supabase Free. La demo usa datos ficticios y no depende de la PC para
  atender solicitudes. SQLite y el ZIP local siguen independientes.
- Cuentas: `admin@siga.example`, `tecnico@siga.example`,
  `sur@siga.example`, `operario@siga.example`. Las claves son privadas y
  distintas de las de la demo local.

Para utilizar Expo Go con la API online, desde la raíz del repositorio:

```powershell
cd src/Siga.Mobile
npm.cmd ci
$env:EXPO_PUBLIC_SIGA_API_URL = "https://siga-demo-k3tn.onrender.com"
npm.cmd start -- --lan
```

Escaneá el QR en la misma Wi-Fi para cargar la app. Una vez cargada, la app
puede consultar la API con datos móviles. No es necesario iniciar Web ni API
localmente. Para una nueva sesión de Expo Go, Metro debe estar disponible.

Render puede suspenderse por inactividad y vuelve a arrancar al recibir una
solicitud; esperá aproximadamente un minuto. Si Supabase se pausa por falta
de uso, reactivá el mismo proyecto desde su panel. No crees otro servicio
ni otra base. La configuración y los registros quedan guardados.

El [procedimiento Render + Supabase](docs/render-supabase.md) recoge el
despliegue verificado, TLS, Gemini y los pasos pendientes de cierre.
