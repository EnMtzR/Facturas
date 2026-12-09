# Empaquetado local: self-contained, solo loopback y datos en el perfil

La PC de la empresa no tiene el SDK ni el runtime de .NET, y quien factura no debe abrir una terminal. La entrega es un ejecutable de Windows autocontenido, con un acceso directo que levanta la aplicación y abre el navegador, escuchando únicamente en la interfaz local.

Decisiones:

1. **Publicación self-contained `win-x64` con el ejecutable en un solo archivo** mediante `scripts/publicar.ps1`. La carpeta publicada también lleva `appsettings.json` e `instalar.*`. El ejecutable incluye el runtime; la PC destino no instala nada. La extracción de las librerías nativas de SQLite se hace a la carpeta temporal del usuario.
2. **Acceso directo en el escritorio** creado por `scripts/instalar.ps1`. Apunta a `Facturas.Web.exe` con el argumento `--abrir-navegador` y directorio de trabajo en la carpeta de instalación. La aplicación abre el navegador en `http://localhost:5049` cuando ya está escuchando. Si se vuelve a pulsar el acceso directo, detecta que ya hay una instancia escuchando y solo abre el navegador.
3. **Sin ventana de consola.** Se publica como `WinExe` y la aplicación se cierra con el botón **Cerrar aplicación** al pie de la página. Cerrar la pestaña del navegador no la detiene.
4. **Solo loopback.** `FacturasHosting.ResolveUrl` acepta únicamente direcciones HTTP cuyo host sea local (`localhost`, cualquier `127.0.0.0/8`, `::1`); cualquier otra configuración cae al valor por omisión. La base de facturación no queda expuesta a la red local.
5. **Sin permisos de administrador.** La aplicación se instala en `%LOCALAPPDATA%\Facturas\App` y la base vive en `%LOCALAPPDATA%\Facturas\facturas.db`. Nadie más en la PC la ve, y el respaldo es copiar ese archivo.
6. **La configuración de Fiscalapi sigue siendo de la máquina.** Las credenciales se leen de variables de entorno o de user-secrets; el paquete publicado no las incluye.

## Considered Options

- **Publicación framework-dependent**: descartada. Obliga a instalar el runtime de .NET en la PC de la empresa y a mantenerlo actualizado.
- **Servicio de Windows o IIS**: descartado. Añade instalación con administrador y no resuelve por sí solo abrir el navegador; el caso de uso es una sola persona frente a una sola PC.
- **Escuchar en `0.0.0.0` o en la IP de la red**: descartado. Expone el historial y el timbrado a cualquiera en la red, sin autenticación (ver ADR-0002).
- **Base de datos junto al ejecutable o en `ProgramData`**: descartada. Junto al ejecutable puede caer en `Program Files` (sin permiso de escritura) o en la virtualización de carpetas de Windows; `ProgramData` es compartida entre usuarios y complica el respaldo.
- **Contenedor o servidor dedicado**: descartado. La operación es una PC de oficina, no infraestructura.
- **Actualización automática**: fuera de alcance. Actualizar es volver a publicar e instalar; la base y su ruta no cambian.

## Consequences

- No hace falta .NET en la PC destino; sí hace falta en la máquina donde se publica (la de desarrollo).
- El respaldo y la restauración son copiar y reemplazar `%LOCALAPPDATA%\Facturas\facturas.db`.
- La aplicación corre con la sesión del usuario: si alguien cierra sesión o apaga la PC, se detiene. Al abrir el acceso directo vuelve a arrancar con los mismos datos.
- El puerto es fijo (`5049`) para que el acceso directo siempre abra la dirección correcta. Si otra aplicación lo ocupa, Facturas no arranca y muestra un aviso; se puede cambiar con `Facturas:Url` siempre que siga siendo loopback. Un segundo doble clic abre el navegador solo si la aplicación que responde en esa dirección es Facturas (se identifica con `/health`), nunca una página ajena.
- El ejecutable pesa ~110 MB por incluir el runtime; a cambio, la instalación es copiar una carpeta.
