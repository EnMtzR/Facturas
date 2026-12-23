# Facturas

Contexto único: la aplicación que convierte el CFDI de un proveedor —o una captura manual— en una factura propia, aplicando un factor al precio cuando el usuario lo pide.

## Documentos

**CFDI de origen**:
El CFDI 4.0 de ingreso que emitió un proveedor y que el usuario carga como punto de partida. No es una **Factura** de este sistema: es la fuente de sus **Conceptos**.
_Avoid_: XML, archivo, factura de compra, comprobante

**Factura**:
El CFDI que este sistema emite a nombre de un **Emisor**, dirigido a un **Receptor** y timbrado por el **Proveedor de timbrado**. Nace siempre de un **Borrador de factura**, nunca directamente de un archivo.
_Avoid_: comprobante fiscal, documento, invoice

**Borrador de factura**:
Conjunto editable de **Conceptos** y datos fiscales antes del **Timbrado**. Puede originarse en un **CFDI de origen** o capturarse desde cero, y una vez abierto se edita igual en ambos casos.
_Avoid_: vista previa, preview, resumen, carrito

**Concepto**:
Una partida de la **Factura**: clave de producto SAT, clave de unidad, unidad, cantidad, valor unitario, importe e impuestos.
_Avoid_: línea, partida, producto

**Complemento de pago**:
El CFDI tipo `P` que documenta el pago de una **Factura** emitida con método `PPD`. Nace de un **Pago** y no es una **Factura**: no tiene **Conceptos** propios ni pasa por un **Borrador de factura**.
_Avoid_: complemento, REP, recibo de pago, pago 2.0

**Estado de la Factura**:
La situación fiscal de una **Factura** frente al SAT: **Vigente**, **Cancelación en trámite**, **Cancelada** o **Cancelación rechazada**. La cancelabilidad que reporta el **Proveedor de timbrado** no es parte del estado: es un dato vivo que solo se muestra al consultar.
_Avoid_: estatus, situación, status

**Cancelación**:
La solicitud al SAT, por medio del **Proveedor de timbrado**, de dejar sin efectos una **Factura** o un **Complemento de pago**, con un motivo del catálogo `c_MotivoCancelacion` y, con el motivo `01`, el UUID del CFDI que la sustituye. Solo aplica a documentos del **Historial**.
_Avoid_: anulación, baja, borrado

**Acuse de cancelación**:
El XML que devuelve el SAT al recibir o rechazar una **Cancelación**, guardado en Base64 dentro de la **Factura** porque la consulta de estado no lo vuelve a entregar.
_Avoid_: comprobante de cancelación, respuesta del SAT

**Historial**:
La lista de las **Facturas** emitidas, de los **Complementos de pago** y de los **Borradores de factura** con **Resultado incierto**. Muestra el tipo de documento, la fecha, el folio, el **Cliente**, el total y el estado; se filtra por rango de fechas, por **Cliente** y por tipo. Cada entrada lleva a su detalle, donde se ven sus **Conceptos** y el UUID del **CFDI de origen** cuando lo tuvo; su XML y su PDF se descargan desde el **Historial** o desde el detalle.
_Avoid_: listado, registro, bandeja

## Actores

**Emisor**:
La persona moral a cuyo nombre se emite la **Factura**, con su RFC, régimen fiscal y domicilio fiscal. El CSD no se guarda en la aplicación: vive en el **Proveedor de timbrado** (ver ADR-0002).
_Avoid_: empresa, contribuyente, issuer

**Cliente**:
La persona física o moral a la que se factura. Al emitir, juega el papel de **Receptor**.
_Avoid_: cuenta, comprador, customer

**Receptor**:
El papel que juega un **Cliente** dentro de una **Factura** concreta: RFC, razón social, domicilio fiscal y régimen fiscal. El uso de CFDI es un dato fiscal de la operación que se siembra desde el **Cliente**.
_Avoid_: destinatario, receiver

**Datos fiscales de la operación**:
Los datos que describen cómo se paga y en qué moneda se emite una **Factura** concreta: **forma de pago** (catálogo `c_FormaPago`), **método de pago** (`PUE` o `PPD`), **uso de CFDI**, **moneda** (`MXN`, `USD` o `EUR`) y **tipo de cambio**. Son propios del **Borrador de factura**: solo el uso de CFDI se siembra desde el **Cliente** al asignarlo o cambiarlo y nunca se escribe de vuelta al Cliente. Con `PPD` la forma de pago queda fija en `99` (Por definir); con una moneda distinta de `MXN` el tipo de cambio es obligatorio y mayor que cero, y con `MXN` vale `1`. La Exportación se queda fija en `01` (No aplica). La tarjeta del editor se rotula **Datos fiscales de esta factura** y el detalle de la Factura **Datos fiscales**.
_Avoid_: datos del cliente, configuración de la factura

**Proveedor de timbrado**:
El servicio externo que sella y timbra una **Factura** ante el SAT y devuelve su UUID. Fiscalapi y Factura Digital son implementaciones reales; el proveedor simulado es un doble de pruebas. La aplicación depende de una interfaz propia y cada documento queda ligado al proveedor que lo emitió.
_Avoid_: PAC, timbrador, Fiscalapi

**Timbrado**:
El acto de enviar una **Factura** al **Proveedor de timbrado** y obtener su UUID y sellos. Una **Factura** sin timbrar no existe fiscalmente.
_Avoid_: emisión, facturación

**Envío por correo**:
La entrega de una **Factura** timbrada al correo registrado del **Cliente**, hecha por el **Proveedor de timbrado** cuando declara esa capacidad. Si no la declara, la **Factura** se entrega descargando su XML y PDF. El correo del **Cliente** es obligatorio para enviar, no para timbrar.
_Avoid_: mandar factura, mail, notificación

**Intento de timbrado**:
La petición que se persiste antes de enviar una **Factura** al **Proveedor de timbrado**: lleva una llave UUID v4 y el cuerpo exacto de la petición. Mientras no se resuelva, impide generar una llave nueva y volver a timbrar.
_Avoid_: solicitud, request, job

**Resultado incierto**:
El estado de un **Borrador de factura** cuando el **Timbrado** pudo haber ocurrido pero no se pudo confirmar. El borrador queda bloqueado para edición y timbrado; la única salida es la **Verificación**. Aparece en el **Historial** marcado En duda y no ofrece descargas.
_Avoid_: error de red, fallo, timeout

**Verificación**:
La acción humana que aclara un **Resultado incierto** según las capacidades del **Proveedor de timbrado**. Con llave de idempotencia reintenta el **Intento de timbrado** con su misma llave y, si la llave expiró, busca la **Factura** ya timbrada por RFC del **Emisor** y del **Receptor**, total, conceptos y rango de fechas. Sin llave de idempotencia (Factura Digital) resuelve por el UUID reportado, busca por serie y folio y, si no aparece, reenvía con la fecha fija y el folio explícito. En ambos casos solo resuelve si hay una única coincidencia; si la encuentra, la registra en el historial; si no, el **Borrador de factura** sigue bloqueado.
_Avoid_: reintento ciego, reemisión, consulta de estado

## Cobranza

**Pago**:
El hecho de que un **Cliente** pagó, total o parcialmente, una o varias **Facturas** `PPD` suyas con una sola transferencia, con su fecha, forma de pago, moneda, monto y número de operación. Existe antes que su **Complemento de pago** —uno por **Pago**— y sobrevive si ese complemento se cancela.
_Avoid_: abono, transacción, recibo

**Estado del Pago**:
La situación de un **Pago** frente a su **Complemento de pago**: **Sin complemento**, **Con complemento** o **Complemento cancelado**. Un **Pago** sin complemento vigente puede editarse o eliminarse; con complemento vigente, no.
_Avoid_: estatus del abono, situación

**Parcialidad**:
El número consecutivo de los **Pagos** que ha recibido una **Factura** `PPD`, contando solo los que tienen un **Complemento de pago** vigente. El primer complemento vigente es la parcialidad 1.
_Avoid_: número de pago, plazo

**Saldo insoluto**:
El importe de una **Factura** `PPD` que todavía no cubre ningún **Pago** con **Complemento de pago** vigente. Al cancelar un complemento, ese importe vuelve al saldo insoluto.
_Avoid_: saldo pendiente, deuda, remanente

## Catálogo

**Producto**:
Un artículo del catálogo, identificado por su **SKU**, con su clave de producto SAT, clave de unidad, unidad y descripción. Es la fuente para elegir **Conceptos** en la captura manual.
_Avoid_: artículo, item, mercancía

**SKU**:
El `NoIdentificacion` de un **Concepto** del **CFDI de origen**, normalizado: sin espacios en los extremos, en mayúsculas y sin espacios dobles. Si viene vacío, el **Producto** se identifica por clave de producto SAT, clave de unidad y descripción normalizada.
_Avoid_: código, clave interna, NoIdentificacion

**Lista negra**:
Conjunto de **Productos** que no se facturan. Es una condición del **Producto**, no un catálogo aparte: un producto está o no está en lista negra. Cuando un **Concepto** de un **CFDI de origen** corresponde a un **Producto** en lista negra, ese **Concepto** se retira del **Borrador de factura**.
_Avoid_: exclusión, bloqueo, filtro

## Cálculo

**Factor**:
Multiplicador único y global que, cuando el usuario lo activa en un **Borrador de factura** de origen XML, se aplica al valor unitario de cada **Concepto**, incluidas las líneas agregadas a mano. El resultado se redondea hacia arriba a una décima de peso. Una vez aplicado a un borrador de origen XML, no se retira. Nunca aplica a un **Borrador de factura** de captura manual.
_Avoid_: margen, markup, utilidad, porcentaje
