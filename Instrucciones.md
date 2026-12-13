# Instrucciones de operación

Todo lo que hay que preparar **fuera** del sistema, y todo lo que el sistema **no** hace y alguien tiene que hacer a mano. Este documento crece y se encoge con cada entrega: cuando un ticket automatice algo de aquí, se borra la línea.

## Poner la aplicación en la PC

La PC donde se factura **no** necesita el SDK ni el runtime de .NET: el paquete es autocontenido.

1. En la máquina de desarrollo, publica:
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts/publicar.ps1
   ```
2. Copia la carpeta `dist\Facturas` a la PC destino.
3. En la PC destino, abre la carpeta y haz doble clic en `instalar.cmd`. Deja la aplicación en `%LOCALAPPDATA%\Facturas\App` y crea el acceso directo **Facturas** en el escritorio.
4. De ahí en adelante se abre con ese acceso directo, que levanta la aplicación y abre el navegador. No hay ventana de consola ni comandos.
5. Para cerrarla, usa el botón **Cerrar aplicación** al pie de cualquier página. Cerrar la pestaña del navegador **no** la detiene: el acceso directo la vuelve a abrir.

La aplicación escucha solo en `http://localhost:5049`: no es accesible desde otra PC de la red. Si el puerto está ocupado por otro programa, Facturas no arranca y muestra un aviso; hay que cerrar ese programa para abrirla.

**Actualizar**: cierra Facturas, publica de nuevo y vuelve a ejecutar `instalar.cmd`. La base de datos y el historial no se tocan.

## Antes de la primera factura

### En el SAT

- **CSD vigente** del RFC emisor — certificado de sello digital, **no** la FIEL. La FIEL no timbra.
- Revisa la fecha de vencimiento. Con el CSD vencido no se puede timbrar, y el sistema no lo puede renovar por ti.

### En Fiscalapi

1. Crear la cuenta y activar la suscripción **Emisión de Facturas CFDI** (base, no incluye timbres).
2. Comprar **timbres** (prepago, no caducan). Sin saldo, el timbrado falla.
3. Subir el **CSD** (`.cer`, `.key` y contraseña) al panel, **una sola vez**. La aplicación nunca lo ve.
4. Verificar los datos del RFC emisor en el panel: razón social **exacta** como está en el SAT, régimen fiscal y domicilio fiscal. Un espacio de más en la razón social hace que el SAT rechace el CFDI.
5. Copiar la **API key**, el **tenant** y el **id de la persona emisora** del ambiente que vayas a usar (`test` para el sandbox, `live` para producción) y cargarlos en la configuración de la máquina (ver abajo). La key de `test` no sirve para facturas reales.

### En la aplicación

6. Configurar el **Emisor**: RFC, razón social, régimen fiscal, código postal de expedición y serie.
7. Configurar el **Factor** en **Configuración**: el multiplicador único que se aplicará al valor unitario cuando se marque la casilla en un borrador de origen XML.
8. Dar de alta los **Clientes** en la pantalla **Clientes**: RFC, razón social, código postal, régimen fiscal, uso de CFDI y correo. El correo es obligatorio si quieres enviar la factura.
9. Llenar la **Lista negra** con los SKU que no se facturan. Para empezar, los servicios de envío de tus proveedores (en las muestras aparecen como `ENVIOXX` y `00165`). Al cargar un CFDI de origen, esos Conceptos se retiran del **Borrador de factura** y se informan con su SKU y descripción; si todos se retiran, el borrador no se puede timbrar.
10. Revisar el **Catálogo de productos**: claves de producto y de unidad SAT. Los productos se dan de alta solos al cargar un CFDI de origen, y también se pueden agregar o corregir a mano en **Productos**. Una clave mal copiada del proveedor se factura mal.

### Configurar Fiscalapi en la máquina

La API key, el tenant y el identificador de la persona emisora son credenciales de facturación: viven solo en la configuración de esa máquina, nunca en la base de datos ni en el repositorio.

En la PC instalada **no hay SDK**, así que se configuran como variables de entorno del usuario, una sola vez:

```powershell
setx Fiscalapi__ApiKey "<api-key>"
setx Fiscalapi__Tenant "<tenant>"
setx Fiscalapi__IssuerPersonId "<id-de-la-persona-emisora-en-Fiscalapi>"
```

El ambiente por omisión es el sandbox (`Test`). Para timbrar de verdad hay que cambiarlo de forma explícita:

```powershell
setx Fiscalapi__Environment "Live"
```

Cierra y vuelve a abrir Facturas después de cambiar cualquier variable. `setx` escribe en el perfil del usuario, no en el sistema: no hace falta ser administrador.

> **Timbrado simulado.** `Timbrado:Provider = "Simulado"` queda solo como doble para pruebas automatizadas y humo sin red. Con `"Fiscalapi"` —el valor por omisión— el timbrado es real y consume timbres.

En la máquina de desarrollo —con SDK— se puede usar user-secrets desde `src/Facturas.Web`:

```powershell
cd src/Facturas.Web
dotnet user-secrets set "Fiscalapi:ApiKey" "<api-key>"
dotnet user-secrets set "Fiscalapi:Tenant" "<tenant>"
dotnet user-secrets set "Fiscalapi:IssuerPersonId" "<id-de-la-persona-emisora-en-Fiscalapi>"
```

El adaptador usa un `HttpClient` propio con timeout de 90 segundos, mayor al fijo de 30 segundos del SDK.

### Humo de timbrado manual

La suite automatizada **nunca** llama a la API real. El humo se ejecuta a mano contra el sandbox:

1. Configura las credenciales con `Fiscalapi:Environment = Test`.
2. Arranca la aplicación y captura el **Emisor**, un **Cliente** y un **Producto**.
3. Crea un **Borrador de factura** manual, agrega un **Concepto** y timbra.
4. Verifica que el UUID y el folio **no** empiecen con `SIM-` y que la Factura aparezca en el historial.
5. Desde el detalle descarga el **XML** y el **PDF**. En el XML confirma `Version="4.0"` y el `TimbreFiscalDigital` con el UUID devuelto.
6. Desde el mismo detalle, envía la factura al correo del **Cliente** y confirma que el resultado queda registrado. Si el proveedor no declara la capacidad de correo, la pantalla lo avisa y deja el XML y el PDF para entregarla a mano.
7. Provoca un rechazo —por ejemplo, un Cliente con régimen fiscal incompatible con su RFC— y confirma que el mensaje aparece en español y que el **Borrador** sigue ahí para corregirlo.
8. Cancela la Factura con el motivo `02`. Confirma que queda **Cancelación en trámite** y que el acuse queda guardado. Pulsa **Consultar estado**; en el sandbox la cancelación se confirma en la primera consulta. Si el SAT rechaza la solicitud, confirma que el mensaje queda guardado y que el botón de cancelar sigue disponible para reintentar.

Los documentos del sandbox no tienen validez fiscal; sirven para comprobar la integración.

## Lo que el sistema no hace

| No hace | Cómo se cubre hoy |
| --- | --- |
| Descargar CFDIs emitidos o recibidos del SAT | Panel de Fiscalapi (Descarga Masiva, módulo aparte). |
| Validar que el CFDI de origen sea auténtico | El sistema **confía en el archivo** que le cargas. Solo verifica su estructura. |
| Guardar el CSD o su contraseña | Vive en Fiscalapi. Si alguien rota el certificado, se hace allá. |
| Usuarios, roles o auditoría | Un solo usuario, sin login. Todos los movimientos son "del sistema". |
| Reintentar un timbrado a ciegas | Solo se reintenta con la misma llave de idempotencia y el mismo cuerpo; nunca se abre una llave nueva para una factura que pudo haberse timbrado. |
| Notas de crédito, nómina, retenciones, IEPS, monedas distintas de MXN, USD y EUR | Fuera de alcance. |
| Inventario, precios de lista, cuentas por cobrar, conciliación de pagos | Fuera de alcance. |
| Pagos con moneda distinta de la de las Facturas, excedentes, anticipos o sustitución de Facturas | Fuera de alcance. |
| Un Pago que cubra Facturas con tasas de IVA distintas entre sí | Fuera de alcance: el complemento todavía no desglosa varias tasas. |
| Facturar sin conexión a internet | El timbrado es en línea. Sin red no hay factura. |

## Cancelar una factura

Desde el **Historial** o desde el detalle de la Factura, el botón **Cancelar** abre el diálogo de cancelación. Elige el motivo del SAT:

- `01` Comprobante emitido con errores con relación: exige el UUID de la Factura que la sustituye. Puedes elegirla de las Facturas del Historial o escribir el UUID a mano; si no está en el Historial, la aplicación solo lo avisa.
- `02` Comprobante emitido con errores sin relación.
- `03` No se llevó a cabo la operación.
- `04` Operación nominativa relacionada en una factura global.

La aplicación envía la solicitud con el identificador de la Factura en Fiscalapi; el CSD sigue viviendo en el panel. El resultado inmediato puede ser:

- **Cancelación en trámite**: el SAT recibió la solicitud. Todavía puede requerir la aceptación del Receptor.
- **Cancelación rechazada**: el SAT la rechazó; el mensaje queda guardado y puedes reintentar.
- **Error de validación**: revisa los datos; la Factura no cambió de estado.

El estado final **no** se asume: se consulta al SAT al abrir el detalle o con **Consultar estado**. Solo esa consulta puede dejar la Factura **Cancelada**. El detalle muestra el motivo, la fecha de la solicitud, el mensaje del proveedor, la cancelabilidad y el acuse, que queda guardado para descargarlo. Una Factura cancelada sigue en el Historial con su XML y su PDF, pero ya no se puede cancelar ni enviar por correo.

Cuando el estado queda en trámite, vuelve a abrir el detalle más tarde o pulsa **Consultar estado**. No es necesario repetir la cancelación: la solicitud ya está en el SAT.

## Registrar un pago y emitir su complemento

Cuando cobras una Factura `PPD`, entra a **Pagos** y pulsa **Registrar pago**. También puedes abrirlo desde el detalle de la Factura con **Registrar pago**, que ya trae el Cliente, la moneda y esa Factura.

1. Elige el Cliente y la moneda. Solo aparecen sus Facturas `PPD` vigentes, con saldo insoluto y en esa moneda.
2. Captura la fecha, la forma de pago real (nunca `99`), el total de la transferencia y el número de operación.
3. Marca las Facturas que cubre la transferencia. El importe pagado, la parcialidad, el saldo anterior, el saldo insoluto y la base de IVA vienen calculados; puedes ajustarlos.
4. La suma de los importes pagados debe igualar el total. Si no coincide, el Pago se guarda pero no se puede emitir; el mensaje dice cuánto falta.
5. Pulsa **Guardar y emitir complemento**. El Pago queda *Con complemento* y el complemento aparece en el Historial etiquetado **Complemento de pago**.

Un Pago sin complemento se puede editar o eliminar. Con complemento vigente, no: primero cancela el complemento. Al cancelarlo, el saldo insoluto vuelve a las Facturas y el Pago queda *Complemento cancelado* para reemitirlo. Una Factura con Pagos registrados no se puede cancelar; el mensaje dice qué Pagos faltan por resolver.

El complemento se envía a Fiscalapi con el Receptor tomado de los datos vigentes del Cliente, uso `CP01`, moneda `XXX` y un documento relacionado por Factura. El envío y la verificación usan el mismo Intento de timbrado que una Factura.

## Cuando el timbrado queda en duda

Si la aplicación muestra **"resultado incierto"**, significa que la petición salió pero no volvió la respuesta. La factura **puede** haberse timbrado y consumido un timbre y un folio.

1. Pulsa **Verificar resultado**. La aplicación reintenta con la misma llave de idempotencia y el mismo cuerpo, y recupera el resultado real.
2. Si la llave ya expiró, busca la factura por el RFC del emisor y del receptor, el total, los conceptos y la fecha. Solo la da por buena si hay una única coincidencia.
3. Si la encuentra, la registra en el historial y libera el borrador. Si sigue sin aparecer o hay más de una candidata, **no emitas otra**. Escribe a soporte de Fiscalapi con la fecha y hora exactas, la serie, el folio y el total.
4. Mientras el resultado sea incierto, el borrador queda bloqueado para edición y timbrado. La verificación es la única salida; solo una persona puede ejecutarla.

Emitir de nuevo "porque no salió" es la forma más común de acabar con dos CFDIs vigentes por la misma venta, y la segunda hay que cancelarla ante el SAT.

## Respaldos

- La base es un solo archivo SQLite en una ruta conocida:
  ```
  %LOCALAPPDATA%\Facturas\facturas.db
  ```
  Normalmente es `C:\Users\<usuario>\AppData\Local\Facturas\facturas.db`.
- **Respaldar** es copiar ese archivo a otro disco. Hazlo con Facturas cerrada (botón **Cerrar aplicación**) para que la copia quede completa; si está abierta, copia también `facturas.db-wal` y `facturas.db-shm` si existen.
- **Restaurar** es cerrar Facturas y reemplazar `facturas.db` por la copia. Al abrir de nuevo desde el acceso directo, el historial está ahí.
- El CSD no se respalda aquí: vive en Fiscalapi.
- Lo que el SAT ya tiene no se pierde: los CFDIs timbrados se pueden recuperar desde el portal del SAT.

## Seguridad

- La API key de Fiscalapi es una credencial de facturación: quien la tenga puede emitir a tu nombre. Vive solo en la configuración de esa máquina.
- Sin login, cualquier persona frente a esa PC puede facturar y cambiar el factor. Si eso deja de ser aceptable, avísalo: se resuelve con autenticación, no con disciplina.

## Revisión mensual

- Saldo de timbres en Fiscalapi.
- Vigencia del CSD (el sistema avisa, pero el aviso no renueva nada).
- Que el total facturado coincida con el reporte de Fiscalapi. Si no coincide, hay facturas emitidas fuera del sistema.
