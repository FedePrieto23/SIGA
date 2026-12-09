# SIGA

SIGA reúne el trabajo agrícola en tres proyectos. `Siga.Web` es la aplicación Blazor, `Siga.Api` sirve los datos y las operaciones con EF Core, y `Siga.Mobile` es la app React Native con Expo. Web y API comparten la base SQLite de la demo. Expo accede a ella mediante la API.

## Requisitos

- SDK de .NET 10 según `global.json` y Visual Studio para trabajar con `SIGA.slnx` en Windows.
- Node.js compatible con Expo SDK 58. Se probó con Node 24. Expo Go compatible en el iPhone para el ensayo físico.
- Puertos 5186, 5188 y 8081 disponibles. Para iPhone, PC y teléfono en la misma Wi-Fi. Python 3 para las pruebas HTTP.

## Arrancar la demo

Actualizá `avance/api-independiente` y abrí terminales PowerShell desde la carpeta de `SIGA.slnx`. Para probar en iPhone, ejecutá `ipconfig` y reemplazá `192.168.1.20` por la IPv4 de tu PC. Usá casos ficticios en la base de demo.

1. **API.** Ejecutá el comando y esperá a que escuche en el puerto 5188.

   ```powershell
   $baseDemo = "$PWD/.local/siga-demo-movil/siga.db"
   dotnet run --project src/Siga.Api --launch-profile Siga.Api -- --Siga:DatabasePath "$baseDemo" --urls "http://127.0.0.1:5188;http://192.168.1.20:5188"
   ```

2. **Blazor.** En otra terminal usá la misma ruta de base. Abrí `http://127.0.0.1:5186` e ingresá como `admin@siga.demo` con la contraseña de demo que aparece en el ingreso. Para trabajar solo con Web y API desde Visual Studio también podés abrir el perfil de solución **SIGA Web + API**.

   ```powershell
   $baseDemo = "$PWD/.local/siga-demo-movil/siga.db"
   dotnet run --project src/Siga.Web --launch-profile "SIGA con API" -- --Siga:DatabasePath "$baseDemo" --Siga:DemoData true
   ```

3. **Expo en iPhone.** Usá la IPv4 del paso 1 y abrí el QR con la cámara del teléfono.

   ```powershell
   cd src/Siga.Mobile
   npm ci
   $env:EXPO_PUBLIC_SIGA_API_URL = "http://192.168.1.20:5188"
   npm start -- --lan
   ```

### Expo web en la misma PC

Antes de arrancar la API, configurá `$env:Siga__ExpoWebOrigin = "http://localhost:8081"` y usá solo `--urls "http://127.0.0.1:5188"` en el paso 1. En la terminal de Expo ejecutá lo siguiente y abrí exactamente `http://localhost:8081`.

```powershell
cd src/Siga.Mobile
npm ci
$env:EXPO_PUBLIC_SIGA_API_URL = "http://127.0.0.1:5188"
$env:CI = "1"
npm run web -- --localhost --port 8081
```

## Prueba de demo

- En Blazor, abrí **Agro Norte → La Esperanza → Potrero 1 → Recorrer sus campañas** y creá una campaña abierta si hace falta. Para probar jornadas, creá una cuenta **Operario** asignada a La Esperanza en **Administrar personas y accesos**. En el cuaderno de la campaña, usá **Planificar tarea** y seleccioná esa cuenta.
- En Expo, ingresá con la cuenta asignada, entrá al potrero, prepará la campaña y tocá **Actualizar tareas** si la asignación es reciente. Con la API inaccesible, guardá una observación con foto y ubicación y una jornada. Los pendientes se conservan por cuenta y URL de API.
- Restablecé el acceso a la misma URL. Esperá el reintento o tocá **Sincronizar ahora**. En Blazor debe quedar un registro por envío confirmado. Si la tarea cambió, usá **Consultar estado de la tarea → Confirmar reenvío**. Una tarea cancelada conserva el pendiente **Para revisar**.
- La [matriz de entrega](docs/entrega.md) tiene los pasos de Windows, el ensayo físico y lo pendiente de confirmación sobre IA y alta de tareas offline. El [documento del obligatorio](docs/obligatorio.md) reúne requisitos y criterios de aceptación. El [ensayo HTTPS compartido](docs/demo-compartida.md) se puede preparar aparte. El [plan de hosting](docs/hosting.md) describe una publicación futura.

## Pruebas locales

```powershell
dotnet build SIGA.slnx -m:1 -p:UseSharedCompilation=false
dotnet run --no-build --project tests/Siga.Checks
python tests/verify_http.py --api-separada
python tests/verify_http.py
```

Las pruebas HTTP usan bases temporales y piden la contraseña de demo. Para automatizarlas, configurá `SIGA_TEST_DEMO_PASSWORD`.
