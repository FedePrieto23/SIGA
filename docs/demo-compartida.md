# Demo compartida por HTTPS

La prueba de Windows confirmó que el archivo SQLite conserva el potrero al reiniciar SIGA. Cada instalación local tiene su propia base. Para el ensayo compartido, Federico y Matías deben abrir la misma URL, servida por una sola copia de Web + API.

## Preparar una copia de prueba

Ejecutá desde la raíz de un checkout de la rama de avance en un host Linux con .NET 10 actualizado (ensayo con runtime 10.0.16) y OpenSSL. Reservá una carpeta privada en un disco persistente. El ejemplo usa `.local/demo-compartida`. Conservá esa carpeta entre arranques y dejá sus permisos restringidos a la cuenta que ejecuta los procesos. En un host con contenedores, usá un volumen local persistente para esos mismos archivos.

```bash
export SIGA_DEMO="$PWD/.local/demo-compartida"
umask 077
mkdir -p "$SIGA_DEMO"/{datos,tls,respaldos}
dotnet publish src/Siga.Web -c Release -m:1 -p:UseSharedCompilation=false -o "$SIGA_DEMO/web"
dotnet publish src/Siga.Api -c Release -m:1 -p:UseSharedCompilation=false -o "$SIGA_DEMO/api"
```

Los comandos de compilación preparan archivos locales. Usá un certificado de prueba para `localhost`. Generá estos archivos una sola vez. El cliente web y el proceso Web deben confiar en el certificado durante el ensayo.

```bash
openssl req -x509 -newkey rsa:2048 -nodes -days 14 \
  -keyout "$SIGA_DEMO/tls/localhost.key" -out "$SIGA_DEMO/tls/localhost.crt" \
  -subj '/CN=localhost' -addext 'subjectAltName=DNS:localhost'
```

En una terminal, prepará una **base ficticia nueva y privada**. Para conservar las bases de otras demos, usá una carpeta de datos nueva en el volumen. La inicialización privada rechaza una base que ya tiene usuarios o empresas. Lee las claves por variables de entorno y nunca las muestra en la web.

```bash
cd "$SIGA_DEMO/web"
read -rsp 'Clave privada del administrador: ' Siga__DemoAdminPassword; echo
read -rsp 'Clave privada del técnico: ' Siga__DemoTecnicoPassword; echo
read -rsp 'Clave privada de la otra empresa: ' Siga__DemoSurPassword; echo
export Siga__DemoAdminPassword Siga__DemoTecnicoPassword Siga__DemoSurPassword
ASPNETCORE_ENVIRONMENT=Development Siga__DemoData=true Siga__DemoPrivada=true \
  Siga__DatabasePath="$SIGA_DEMO/datos/siga.db" \
  dotnet Siga.Web.dll --urls http://127.0.0.1:5240
unset Siga__DemoAdminPassword Siga__DemoTecnicoPassword Siga__DemoSurPassword
```

Usá tres claves distintas de al menos 16 caracteres, con mayúsculas, minúsculas, números y símbolos. Esperá el arranque y detené esa terminal con Ctrl+C. La inicialización aplica las migraciones de EF y crea los datos ficticios. Hacela solo una vez, en loopback. Antes de arrancar una versión nueva con una base existente, verificá un respaldo y conservá el mismo volumen.

## Arrancar Web y API

En cada terminal definí `SIGA_DEMO` con la misma ruta absoluta. Para el ensayo local, copiá estas variables a las dos terminales. Se usa HTTPS de extremo a extremo y se conserva la carpeta de claves junto a la base.

```bash
export ASPNETCORE_ENVIRONMENT=Production
export Siga__DatabasePath="$SIGA_DEMO/datos/siga.db"
export ASPNETCORE_Kestrel__Certificates__Default__Path="$SIGA_DEMO/tls/localhost.crt"
export ASPNETCORE_Kestrel__Certificates__Default__KeyPath="$SIGA_DEMO/tls/localhost.key"
export SSL_CERT_FILE="$SIGA_DEMO/tls/localhost.crt"
```

Primero iniciá la API, accesible dentro del host. Dejá `Siga__DemoData` sin configurar en ambos procesos.

```bash
cd "$SIGA_DEMO/api"
dotnet Siga.Api.dll --urls https://localhost:5241
```

En la otra terminal iniciá Blazor. El proxy de SIGA sirve `/api/` a través de la misma URL de entrada.

```bash
cd "$SIGA_DEMO/web"
Siga__ApiUrl=https://localhost:5241 dotnet Siga.Web.dll --urls https://localhost:5242
```

Abrí `https://localhost:5242` con un navegador que confíe en el certificado de prueba. En Expo, usá como `EXPO_PUBLIC_SIGA_API_URL` esa misma URL de Web, con el nombre accesible y certificado confiable para el teléfono.

## Ensayar desde dos redes

1. Si ya tienen una red privada que conecta los dos equipos al mismo host, usen el nombre del host que resuelve dentro de esa red. Para esta variante, reemplazá solo en la terminal Web el certificado y la clave por unos válidos para ese nombre. Configurá `AllowedHosts` con dicho nombre, cambiá el bind de Web a la IP de la red privada y dejá el puerto 5241 en loopback. Conservá la confianza de Web en el certificado interno de la API. Ambos dispositivos deben confiar en el certificado del nombre compartido. Sin una ruta privada ya habilitada, hagan el ensayo local y dejen pendiente la prueba de dos redes.
2. Federico abre la URL compartida desde su Wi-Fi y Matías la abre desde otra Wi-Fi o desde datos móviles. Ambos entran a la misma empresa con cuentas de demo autorizadas. Federico crea **Potrero demo compartida** en **La Esperanza**. Matías recarga el establecimiento y comprueba que aparece el mismo registro. Si agrega una observación con foto, Federico debe verla en el cuaderno sin cambiar de URL.
3. Detené y volvé a iniciar Web y API con las mismas rutas. Repetí la consulta del potrero y abrí la foto. La base conserva ambos. Desde una terminal en `$SIGA_DEMO/web`, hacé y verificá un respaldo con un nombre nuevo.

   ```bash
   respaldo="$SIGA_DEMO/respaldos/demo-$(date -u +%Y%m%dT%H%M%SZ).zip"
   Siga__DatabasePath="$SIGA_DEMO/datos/siga.db" dotnet Siga.Web.dll --respaldo "$respaldo"
   dotnet Siga.Web.dll --verificarRespaldo "$respaldo"
   ```

Antes de habilitar acceso externo, hace falta aprobar un host Linux con acceso administrativo, disco local persistente, dominio HTTPS confiable y un presupuesto mensual si es pago. Confirmar la ruta privada o la entrada HTTPS y crear cuentas separadas con claves privadas. Mantener el endpoint interno de la API en loopback. La base de prueba local con contraseñas conocidas queda fuera del despliegue. Ensayen restauración en una instancia aislada y comprueben que los archivos y claves queden en el volumen persistente. [Plan de hosting](hosting.md)

Para publicar sin una PC encendida, se eligió la [opción gratuita Render + Supabase](render-supabase.md). Este ensayo HTTPS local con SQLite queda como respaldo.
