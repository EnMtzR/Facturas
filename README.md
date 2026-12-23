# Facturas

Aplicación web local para emitir facturas a partir de un CFDI de proveedor.

## Requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download) para desarrollo.

## Arrancar la aplicación

```powershell
dotnet run --project src/Facturas.Web
```

La aplicación abre en `http://localhost:5049` y solo escucha en la interfaz local. En el primer arranque la base SQLite se crea y migra sola en `%LOCALAPPDATA%\Facturas\facturas.db`; la ruta se puede cambiar con `Facturas:DataDirectory`.

## Instalar en la PC de la empresa

La PC donde se factura **no** necesita el SDK ni el runtime de .NET. La publicación es *self-contained* y el acceso directo levanta la aplicación y abre el navegador.

1. En una máquina con el SDK, publica el ejecutable:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/publicar.ps1
```

2. Copia la carpeta `dist\Facturas` a la PC destino (o usa esa misma máquina).
3. En la PC destino, abre la carpeta copiada y haz doble clic en `instalar.cmd` (o ejecuta `scripts/instalar.ps1` si estás en el repositorio).

El instalador copia la aplicación a `%LOCALAPPDATA%\Facturas\App` y crea el acceso directo **Facturas** en el escritorio. No requiere permisos de administrador. Desde ahí en adelante, la persona que factura solo abre ese acceso directo: no hay terminal, consola ni comandos. Para cerrar la aplicación se usa el botón **Cerrar aplicación** al pie de la página; cerrar la pestaña del navegador no la detiene. Un segundo doble clic en el acceso directo solo abre el navegador.

La base vive en `%LOCALAPPDATA%\Facturas\facturas.db`. El respaldo es copiar ese archivo; el procedimiento está en `Instrucciones.md`.

## Configurar el Emisor

En la pantalla **Emisor** se capturan una sola vez el RFC, la razón social, el régimen fiscal, el código postal de expedición y la serie. Esos datos se reutilizan en todas las facturas.

Los datos se validan en el dominio y el mensaje de error se muestra en español, junto al campo que lo provocó.

## Catálogo de Productos

En **Productos** se da de alta y se edita el **SKU**, la clave de producto SAT, la clave de unidad, la unidad y la descripción. El **SKU** se guarda normalizado: sin espacios en los extremos, en mayúsculas y sin espacios dobles. No se permite repetirlo, y el mensaje de error indica el SKU que ya existe.

Cada Producto se puede marcar en **Lista negra** desde la lista, desde su pantalla de edición o desde la vista **Lista negra**, que muestra solo los Productos marcados. Un Producto en lista negra no se factura: no aparece en el selector de la factura manual y el sistema rechaza agregarlo directamente a un **Borrador de factura**.

## Factor

En **Configuración** se captura el valor único del **Factor**: el multiplicador que se aplica al valor unitario de los Conceptos de un Borrador de factura de origen XML. Un cambio de Factor aplica solo a los borradores nuevos; los borradores y facturas que ya existen conservan el valor con el que nacieron. Mientras no se configure, los borradores de origen XML no ofrecen la casilla para aplicarlo.

En el editor de un borrador de origen XML aparece una casilla con el valor vigente del Factor. Al marcarla, el valor unitario de todos los Conceptos —incluidos los agregados a mano— se multiplica por el Factor y se redondea hacia arriba a una décima de peso; el importe se reconstruye como cantidad × valor unitario. La casilla no existe en la captura manual y, una vez aplicada, no se puede desmarcar. La única salida es **Recargar XML y descartar borrador**, que reemplaza el borrador por uno nuevo cargado desde el archivo.

## Cargar CFDI de origen

En **Facturas** se sube un CFDI 4.0 de ingreso desde disco. Cada **Concepto** del archivo se copia al **Borrador de factura**, conservando cantidad, clave de producto SAT, clave de unidad, unidad, descripción, valor unitario y tasa de IVA. Los **Productos** nuevos se dan de alta solos y los existentes se actualizan por **SKU**, sin duplicarse. Si el `NoIdentificacion` viene vacío, la llave del Producto cae a clave de producto SAT + clave de unidad + descripción normalizada (ver ADR-0001); si esa llave excede el límite del SKU, se acorta con un hash estable de la llave completa.

Un archivo que no es un CFDI 4.0 de ingreso se rechaza con un mensaje en español que indica qué falta. Los **Conceptos** con una tasa de IVA distinta de 16% se marcan en el editor para que la persona decida si continúa.

Los **Conceptos** cuyo **SKU** corresponde a un **Producto** en **Lista negra** no entran al **Borrador de factura**: al terminar la carga se informa cuántos se retiraron y cuáles, con su **SKU** y descripción. Un **SKU** desconocido sí se da de alta y entra al borrador. Si todos los **Conceptos** se retiran, el borrador queda sin partidas y no se puede timbrar.

## Clientes y facturación manual

En **Clientes** se da de alta y se edita el RFC, la razón social, el código postal, el régimen fiscal y el uso de CFDI. El correo es opcional.

En **Facturas** se crea un **Borrador de factura** y se abre el editor. Ahí se elige un Cliente y se agregan Conceptos eligiendo un **Producto** del catálogo; el selector muestra el SKU y la descripción, y se puede buscar por cualquiera de los dos. Al agregarlo, el Concepto toma del Producto su clave de producto SAT, clave de unidad, unidad y descripción; la descripción, la cantidad y el valor unitario se editan en línea en la tabla de Conceptos y se guardan solos: 600 ms después de la última tecla, al salir del campo o al presionar Enter. El guardado es por AJAX: actualiza el importe, los impuestos y el total de la fila y el resumen, sin recargar; si el servidor rechaza el dato, deja el campo marcado con el motivo y no mueve los totales. La descripción editada no toca el **Producto** del catálogo. Los Conceptos se eliminan con el icono de papelera, que pide confirmación. Una cantidad, un valor o una descripción inválidos bloquean el Timbrado hasta corregirlos, y el botón espera a los guardados pendientes mostrando **Guardando…**. Si el navegador no ejecuta JavaScript, el formulario de cada fila conserva el envío clásico con Enter y recarga. El subtotal, los impuestos y el total se recalculan en cada edición con dos decimales.

La tarjeta **Datos fiscales de esta factura** captura el método de pago (`PUE` o `PPD`), la forma de pago, el uso de CFDI, la moneda (`MXN`, `USD` o `EUR`) y el tipo de cambio. Solo el uso de CFDI se siembra desde el Cliente al asignarlo o cambiarlo; los demás datos son propios de la operación y se conservan. Con `PPD` la forma de pago queda fija en `99` (Por definir) y el cobro se registra en **Pagos** para emitir su complemento. Con una moneda distinta de `MXN` el tipo de cambio se captura y debe ser mayor que cero; con `MXN` vale `1` y no se muestra. La Factura emitida guarda una copia de estos datos y los totales del borrador, del detalle y del historial muestran el código de moneda.

El **Timbrado** pasa por una interfaz propia (`IStampProvider`). El adaptador real usa el SDK oficial de Fiscalapi con un `HttpClient` propio de 90 segundos —el SDK fija 30— y el emisor se envía por referencia: el CSD vive en el panel de Fiscalapi y esta máquina nunca lo recibe (ver ADR-0002 y ADR-0003). Al timbrar, la Factura aparece en el historial con fecha, folio, Cliente, total y estado. El historial se filtra por rango de fechas y por Cliente, y desde el detalle se ven los Conceptos con sus importes e impuestos —una Factura emitida antes de esta versión no tiene esa copia y lo indica—, el UUID del CFDI de origen cuando lo tuvo, y se descargan el XML timbrado y el PDF desde el historial o desde el detalle. Un Borrador de factura con Timbrado incierto también aparece en el historial, marcado **En duda** y sin descargas, con acceso directo a la verificación.

Desde el detalle de la Factura también se puede enviar por correo al Cliente. El envío lo hace el Proveedor de timbrado y solo se ofrece cuando declara esa capacidad y el Cliente tiene correo registrado; si el envío falla, el motivo se guarda y se muestra. Cuando el Proveedor no puede enviar correo, la pantalla lo avisa y deja el XML y el PDF para entregar la factura por otra vía. Una Factura cancelada conserva su XML, su PDF y su acuse, pero ya no ofrece el Envío por correo.

## Cancelación de facturas

Desde el Historial o desde el detalle de una Factura se puede pedir su **Cancelación** al SAT. El diálogo captura el motivo del catálogo `c_MotivoCancelacion`; con el motivo `01` exige el UUID de la Factura que la sustituye, que se puede elegir de las Facturas del Historial o escribir a mano. Si no está en el Historial solo se avisa: la cancelación no se bloquea por eso.

La solicitud se envía por el identificador de la Factura en el Proveedor de timbrado, así que Fiscalapi firma con el CSD de su panel y esta máquina sigue sin necesitar certificados. Un `200` deja la Factura en **Cancelación en trámite**; un `422` la deja en **Cancelación rechazada** con el mensaje del SAT y permite reintentar; un `400` muestra el error de validación y no cambia el estado. La cancelación nunca bloquea la aplicación.

El estado final solo se confirma consultando al SAT. La consulta se dispara al abrir el detalle y con el botón **Consultar estado**; solo esa consulta puede dejar la Factura **Cancelada**. El detalle muestra el estado, el motivo, la fecha de la solicitud, el último mensaje del proveedor, la cancelabilidad en vivo (*Cancelable con aceptación*, *sin aceptación* o *No cancelable*) y el acuse del SAT, que se guarda en Base64 porque la consulta de estado no lo vuelve a entregar. Una Factura cancelada sigue visible en el Historial con su XML y su PDF descargables, sin acciones de cancelación ni de correo. El estado y el acuse sobreviven a un reinicio de la aplicación (ver ADR-0006).

Una Factura con Pagos registrados no se puede cancelar: el mensaje dice cuántos Pagos tienen complemento vigente y cuántos no, y qué hay que cancelar o eliminar primero.

## Pagos y complemento de pago

Con método `PPD` el cobro se registra en **Pagos** y desde ahí se emite su **Complemento de pago** (CFDI tipo `P`). Un Pago es una sola transferencia que puede cubrir varias Facturas `PPD` del mismo Cliente y la misma moneda; cada Factura entra como documento relacionado con su parcialidad, saldo anterior, importe pagado, saldo insoluto y base de IVA. El Pago existe antes que su complemento y sobrevive si el complemento se cancela (ver ADR-0007).

La pantalla **Pagos** lista todos los Pagos —*Sin complemento*, *Con complemento* y *Complemento cancelado*— y se filtra por Cliente y rango de fechas. El detalle de una Factura `PPD` conserva el botón **Registrar pago**, que abre la misma pantalla con el Cliente, la moneda y esa Factura prellenados.

El formulario captura la fecha, la forma de pago (sin `99`), la moneda, el total de la transferencia y el número de operación. Debajo, por cada Factura candidata, marca las que cubre y captura el importe pagado; el saldo insoluto, la parcialidad y la base de IVA vienen calculados y se pueden ajustar. La suma de los importes pagados debe igualar el total para poder emitir. El Pago guardado se puede editar o eliminar mientras no tenga un complemento vigente; con complemento vigente, no.

Al emitir, el complemento va como CFDI tipo `P` con moneda `XXX`, tipo de cambio y equivalencia `1`, el Receptor con `CP01` tomado de los datos **vigentes del Cliente**, la misma Serie del Emisor y un documento relacionado por Factura. Si el RFC de una Factura no coincide con el del Cliente, la emisión se bloquea y pide sustituir primero la Factura. El timbrado pasa por el mismo Intento persistido y la misma verificación que una Factura (ver ADR-0004).

El complemento timbrado aparece en el **Historial** etiquetado como Complemento de pago, con su XML y su PDF descargables y el mismo Envío por correo que una Factura. Cancelarlo devuelve el saldo insoluto a todas las Facturas relacionadas y deja el Pago reemisible; el Historial conserva el complemento cancelado y el nuevo si se reemite.

El Proveedor de timbrado se elige en `Timbrado:Provider`. El valor por omisión es `Fiscalapi`; `Facturadigital` usa la API REST v5 de Factura Digital y `Simulado` existe solo como doble para pruebas y humo sin red. La selección decide quién timbra documentos nuevos: cada Factura emitida, Complemento de pago e Intento de timbrado guarda el proveedor que lo emitió y las operaciones posteriores (descargas, correo, cancelación, consulta de estado y verificación) se enrutan a ese proveedor aunque la máquina cambie de configuración (ver ADR-0008). La API key, el tenant, el identificador de la persona emisora y el ambiente (`Test` o `Live`) de Fiscalapi, así como la API key y el ambiente (`Sandbox` o `Produccion`) de Factura Digital, se leen de la configuración de la máquina —variables de entorno o user-secrets—, nunca de la base de datos ni del repositorio. Sin esa configuración la aplicación sigue abriendo, pero al timbrar explica en español qué falta.

## Timbrado con Fiscalapi

1. En Fiscalapi, sube el CSD del Emisor y copia el identificador de esa persona.
2. Configura las credenciales en la máquina, por ejemplo con user-secrets desde `src/Facturas.Web`:

```powershell
dotnet user-secrets set "Fiscalapi:ApiKey" "<api-key-del-ambiente>"
dotnet user-secrets set "Fiscalapi:Tenant" "<tenant>"
dotnet user-secrets set "Fiscalapi:IssuerPersonId" "<id-de-la-persona-emisora>"
```

3. El ambiente por omisión es `Test` (sandbox). Para facturar en producción cámbialo explícitamente:

```powershell
$env:Fiscalapi__Environment = "Live"
```

En la PC instalada no hay SDK: ahí las mismas credenciales se configuran como variables de entorno del usuario con `setx` (ver `Instrucciones.md`).

## Timbrado con Factura Digital

1. En Factura Digital, carga el CSD de la cuenta dueña de la `X-Api-Key` y configura los rangos de folios de la `Serie` del Emisor para los tipos `I` y `P`. El adaptador no envía `Emisor.Rfc` ni `Emisor.Nombre`: la API los toma de la cuenta.
2. Configura la llave y el ambiente (por omisión `Sandbox`; `Produccion` es una decisión explícita):

```powershell
$env:Timbrado__Provider = "Facturadigital"
$env:Facturadigital__ApiKey = "<api-key-del-ambiente>"
$env:Facturadigital__Environment = "Sandbox"
```

3. `Facturadigital:TimeoutSeconds` vale 180 por omisión y nunca menos de 150, porque la API puede esperar hasta 120 segundos al proveedor de timbrado.
4. Al timbrar se guardan localmente el XML y el PDF devueltos por la respuesta. Ante un `5034` no se reintenta automáticamente: la verificación resuelve por el UUID reportado, busca por serie y folio y solo si no aparece reenvía con la fecha fija y el folio explícito (ver ADR-0009). Esta recuperación queda provisional hasta validarla contra Factura Digital Sandbox.

El humo contra el sandbox se ejecuta a mano; la suite automatizada nunca llama a la API real. Los pasos están en `Instrucciones.md`.

## Idempotencia y resultado incierto

Antes de enviar una factura a timbrar, la aplicación guarda el **Intento de timbrado** con una llave UUID v4 y el cuerpo exacto de la petición. La llave viaja al Proveedor de timbrado y permite recuperar el resultado original sin timbrar otra vez.

Si el Proveedor responde con un timeout o un error 5xx, la aplicación reintenta **una vez** con la misma llave y el mismo cuerpo cuando el proveedor declara que tiene llave de idempotencia (Fiscalapi y el simulado). Si el reintento también deja el resultado en duda, el borrador queda **bloqueado en estado incierto**: no se puede editar, recargar ni volver a timbrar. La pantalla explica que la factura pudo haberse timbrado y ofrece **Verificar resultado**. Factura Digital no tiene llave de idempotencia, así que no se reintenta automáticamente y su verificación sigue la estrategia de ADR-0009.

Con Fiscalapi o el simulado, la verificación reintenta el intento con su llave original y, si la llave ya expiró, busca la factura por RFC del emisor y del receptor, total, conceptos y rango de fechas. Con Factura Digital resuelve por el `context.uuid` del `5034`, si no busca por serie y folio y solo si no aparece reenvía con la fecha fija y el folio explícito. En todos los casos solo resuelve si hay exactamente una coincidencia; si hay varias, no adivina. Si la encuentra, la registra en el historial y libera el borrador; si no, el borrador sigue bloqueado y la aplicación pide no emitir otra factura. En ningún caso se genera una llave nueva de forma automática para una factura que ya tuvo un intento sin resolver. Si el Borrador es anterior a que el Uso de CFDI fuera propio de la factura, la verificación lo recupera del cuerpo del Intento original para que la Factura conserve el dato que se envió.

## Pruebas

```powershell
dotnet test
```

Las pruebas cubren la validación del dominio, la normalización e identidad del SKU, el cálculo de totales, el parser del CFDI de origen contra las dos muestras del repositorio, el cálculo del Factor y su redondeo hacia arriba, la persistencia contra una base SQLite temporal y el flujo web completo: alta de Producto y Cliente, lista negra de Productos y su exclusión del selector de la factura manual y del borrador cargado desde un CFDI de origen, carga de un CFDI de origen con alta automática de Productos, configuración y aplicación del Factor con su recarga de XML, captura del borrador desde el catálogo, edición en línea de Conceptos por AJAX con su validación y el respaldo del POST clásico, datos fiscales de la operación con su siembra desde el Cliente y el bloqueo `PPD`/`99`, tipo de cambio obligatorio con moneda extranjera, totales con código de moneda, timbrado con el doble simulado, descarga de XML y PDF, rechazo del proveedor conservando el borrador e historial, el detalle con sus Conceptos y el UUID del CFDI de origen, el filtrado del historial por fechas y Cliente, la entrada en duda sin descargas, incluida la lectura de los datos después de reiniciar la aplicación. También se prueban el reintento idempotente ante timeout, el 500 persistente, la verificación con la misma llave, la búsqueda por receptor y fechas, la compatibilidad de la verificación con un Intento persistido antes de modelar los datos fiscales, el bloqueo del borrador incierto y su persistencia tras reiniciar, y el Envío por correo con las dos variantes del doble: proveedor que declara la capacidad y proveedor que no. La Cancelación se prueba en el dominio, en el adaptador de Fiscalapi con un cliente en memoria y en el flujo web: motivo 01 sin UUID, `200` en trámite, `422` rechazada con el mensaje del SAT, consulta de estado como única vía a Cancelada, etiquetas del Historial, detalle sin acciones cuando ya no aplican y persistencia del estado y del acuse al reabrir la base. Los Pagos se prueban en el dominio, en el adaptador de Fiscalapi y en el flujo web: alta con varias Facturas, parcialidades y saldos, suma distinta del total que impide emitir, complemento tipo `P` con `CP01` y `XXX`, intento persistido y verificación, cancelación que devuelve el saldo y permite reemitir, edición y borrado solo sin complemento vigente, etiqueta y filtro del Historial, y bloqueo de la cancelación de una Factura con Pagos. El arranque se prueba con la carpeta de datos, la dirección local obligatoria, la bandera del navegador, el botón de cierre y la creación de la base en la carpeta configurada. El adaptador de Fiscalapi se prueba con un cliente en memoria: **ningún test automatizado llama a la API real**.

## Estructura

- `src/Facturas.Domain`: reglas del negocio, sin dependencias de ASP.NET ni de base de datos.
- `src/Facturas.Web`: aplicación ASP.NET Core MVC y adaptadores de persistencia (EF Core + SQLite).
- `tests/Facturas.Domain.Tests`: validación del dominio.
- `tests/Facturas.Web.Tests`: persistencia y flujo web contra una base temporal.
- `scripts`: publicación self-contained e instalación con acceso directo en la PC.

## Migraciones

Al agregar o cambiar entidades:

```powershell
dotnet tool restore
dotnet ef migrations add NombreDeLaMigracion --project src/Facturas.Web --output-dir Data/Migrations
```

La aplicación aplica las migraciones pendientes en cada arranque.
