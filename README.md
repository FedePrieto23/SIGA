# SIGA

SIGA reúne el trabajo agrícola en tres proyectos. `Siga.Web` es la aplicación Blazor, `Siga.Api` sirve los datos y las operaciones con EF Core, y `Siga.Mobile` es la app React Native con Expo. Web y API comparten SQLite en la demo local. La configuración de despliegue selecciona PostgreSQL para la demo compartida. Expo accede a ella mediante la API.

## Requisitos

- SDK de .NET 10 (probado con 10.0.405, runtime 10.0.16) según `global.json` y Visual Studio para trabajar con `SIGA.slnx` en Windows.
- Node.js compatible con Expo SDK 58. Se probó con Node 24. Expo Go compatible en el iPhone para el ensayo físico.
- Puertos 5186, 5188 y 8081 disponibles. Para iPhone, PC y teléfono en la misma Wi-Fi. Python 3 para las pruebas HTTP.

## Arrancar la demo en Windows

Desde la carpeta de `SIGA.slnx`, actualizá la rama y cerrá las sesiones anteriores de Visual y PowerShell. Ejecutá:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Iniciar-SIGA.ps1
```

Elegí la red que comparte el celular si hay varias. El script usa `.local/siga-demo-movil/siga.db`, la ruta de los ensayos previos. Si el archivo ya existe, lo reutiliza. Los procesos abiertos por el lanzador usan SQLite aunque la consola tenga variables de PostgreSQL. Muestra los puertos ocupados, espera API y Web y luego abre Expo con el QR. Para finalizar, usá Ctrl+C en cada terminal. Visual Studio puede quedar abierto para mostrar el código.

### Respaldo manual con tres terminales

Actualizá `avance/api-independiente` y abrí terminales PowerShell desde la carpeta de `SIGA.slnx`. Para probar en iPhone, ejecutá `ipconfig` e ingresá la IPv4 de tu PC cuando se solicite. Usá casos ficticios en la base de demo.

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

## Prueba de demo

- En Blazor, abrí **Agro Norte → La Esperanza → Potrero 1 → Recorrer sus campañas** y creá una campaña abierta si hace falta. Para probar jornadas, creá una cuenta **Operario** asignada a La Esperanza en **Administrar personas y accesos**. En el cuaderno de la campaña, usá **Planificar tarea** y seleccioná esa cuenta.
- En el Cuaderno web, elegí **Observaciones**, **Tareas y jornadas** o **Costos** (si tenés permiso). Las dos acciones de registro quedan arriba y las jornadas se despliegan por tarea. Para consultar varias campañas, entrá desde la empresa a **Problemas, resultados y costos** y filtrá por establecimiento, potrero y campaña.
- En Expo, ingresá con la cuenta asignada. La tarjeta **Tareas** de Inicio muestra las tareas abiertas de todos tus potreros. Tocala para abrir **Mis tareas** y **Ver tarea** para ir a sus instrucciones y jornada. También podés llegar desde el aviso. La lista se actualiza cada 15 segundos con la app abierta; sin conexión se conserva la última consulta por cuenta. Con la API inaccesible, guardá una observación con foto y ubicación y una jornada. Los pendientes se conservan por cuenta y URL de API. Para recuperar uno anterior, usá la misma cuenta y URL, y tocá **Reintentar observación** si quedó retenido por el error de fecha.
- Restablecé el acceso a la misma URL. Tanto Campo como Expo reintentan tras una pausa de 12 segundos si falta conexión o respuesta del servidor, mientras estén abiertos. **Reintentar ahora** es el respaldo manual. Los errores de datos o permisos quedan para revisar y conservan el pendiente. En Blazor debe quedar un registro por envío confirmado. Si la tarea cambió, usá **Consultar estado de la tarea → Confirmar reenvío**. Una tarea cancelada conserva el pendiente **Para revisar**.
- La [matriz de entrega](docs/entrega.md) tiene los pasos de Windows, el ensayo físico y lo pendiente de confirmación sobre IA y alta de tareas offline. El [documento del obligatorio](docs/obligatorio.md) reúne requisitos y criterios de aceptación. El [ensayo HTTPS compartido](docs/demo-compartida.md) se puede preparar aparte. El [despliegue Render + Supabase](docs/render-supabase.md) describe la opción gratuita pendiente de autorización. El [chat de SIGA](docs/asistente.md) consulta registros con los permisos de la cuenta. La demo opcional Gemini permanece desactivada sin clave y confirmación del nivel gratuito; solo admite consultas e imagen ficticias.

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
