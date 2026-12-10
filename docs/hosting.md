# SIGA — Plan de hosting

La publicación elegida es [Render Free y Supabase Free](render-supabase.md). El diseño anterior de **SQLite en un único servidor con disco persistente** queda como alternativa de ensayo local, con Blazor y la API como procesos separados. Serviría ambos mediante un proxy inverso en el mismo dominio HTTPS. Expo apuntaría a esa URL pública. La [demo HTTPS](demo-compartida.md) ensaya esta topología usando el proxy de SIGA y una base de prueba.

## Diseño

1. **HTTPS y acceso.** Publicar el dominio con TLS. Dejar a Blazor como entrada única y usar su proxy para `/api/`. Si se agrega un proxy de borde, debe admitir también el canal WebSocket de Blazor. Mantener los puertos de ambos procesos fuera del acceso público. Configurar hosts permitidos y la confianza en el proxy, de modo que ASP.NET Core reconozca el esquema HTTPS original. Verificar autenticación por cookie en la web y por token en Expo. [Proxy inverso en ASP.NET Core](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer)
2. **Datos y claves.** Montar el mismo disco local persistente en los dos procesos y apuntar `Siga__DatabasePath` al mismo archivo. Configurar `Siga__ApiUrl` para que Blazor acceda a la API interna. Mantener persistente y protegida la carpeta `keys` junto a la base. Las fotos actualmente están en SQLite, así que viajan con la base y sus respaldos. Desactivar los datos de demo y preparar las cuentas iniciales fuera del código. [SQLite WAL](https://sqlite.org/wal.html)
3. **Respaldos y restauración.** Programar el respaldo consistente que ya usa SIGA, guardar copias cifradas fuera del servidor y definir retención, responsables y alertas por fallos. Respaldar las claves de sesión aparte, con acceso restringido. Restaurar en una instancia aislada y comprobar integridad, historial y huellas de las fotos antes de dar el respaldo por válido. Ensayar reinicios con el disco persistente montado.
4. **Validación previa.** Desde un teléfono fuera de la Wi-Fi del servidor, comprobar que HTTPS permite ingresar, descargar campañas y enviar observación con foto, ubicación y jornada. Interrumpir y restablecer la red, repetir un envío y verificar que la web muestra un registro. Comprobar reinicio y restauración sin perder datos.

## Opciones de persistencia

| Opción | Cuándo conviene | Trabajo adicional |
| --- | --- | --- |
| SQLite con disco persistente local | Primera entrega o piloto de un solo servidor. Conserva migraciones, consultas y respaldo de fotos actuales. | Mantener API y Blazor en el mismo host, vigilar espacio y contención de escritura, automatizar copias fuera del host y ensayar recuperación. |
| Base administrada, por ejemplo PostgreSQL | Cuando hagan falta varias instancias, disponibilidad gestionada o más concurrencia de escritura. | Cambiar el proveedor de EF en ambos procesos, crear migraciones para ese motor, trasladar y cotejar datos y fotos. Probar concurrencia, tipos, fechas, permisos, respaldo y reversión de la migración. Dimensionar el volumen de fotos antes de decidir si llevarlas a almacenamiento de objetos. |

La configuración de ambos proveedores y las migraciones PostgreSQL están preparadas. El despliegue externo queda pendiente de aprobación. [Migraciones de EF Core con varios proveedores](https://learn.microsoft.com/ef/core/managing-schemas/migrations/providers)
