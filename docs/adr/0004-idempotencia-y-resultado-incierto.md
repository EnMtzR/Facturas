# Idempotencia y resultado incierto

Un timeout o un 5xx al timbrar **no** significa que la factura no se emitió: Fiscalapi puede haber reservado timbre y folio y no los devuelve. Reintentar a ciegas duplica la factura; no reintentar nunca deja ventas sin factura. La aplicación resuelve la duda sin adivinar:

1. Antes de enviar, persiste el **Intento de timbrado** con una llave UUID v4 y el cuerpo exacto de la petición (incluida la fecha de emisión).
2. Ante timeout o 5xx, reintenta **una vez** con la misma llave y el mismo cuerpo. Fiscalapi devuelve el resultado original si ya se timbró.
3. Si el reintento sigue sin confirmar, bloquea el **Borrador de factura** en estado incierto: no se edita ni se vuelve a timbrar.
4. La acción **Verificar resultado** reintenta con la llave original y, si la llave expiró (24 h), busca la factura por RFC del emisor y del receptor, total, conceptos y rango de fechas. Solo resuelve si hay exactamente una coincidencia; si hay varias, no adivina. Si la encuentra, la registra; si no, el borrador sigue bloqueado.
5. Nunca se genera una llave nueva de forma automática para una factura con un intento sin resolver.

## Considered Options

- **Reintentar a ciegas con una llave nueva**: descartada. Es la forma más común de terminar con dos CFDI vigentes por la misma venta.
- **No reintentar nunca y dejar el borrador bloqueado sin verificación**: descartada. Deja al usuario sin salida y no aprovecha que la llave de idempotencia hace seguro el reintento.
- **Esperar un webhook de creación**: descartada. Fiscalapi no emite ese evento.
- **Intentos en memoria**: descartada. Un reinicio de la aplicación perdería la llave y el cuerpo, y la única opción sería adivinar.

## Consequences

- Existe una tabla de Intentos de timbrado con la llave y el cuerpo; la llave es única. El intento resuelto se conserva como bitácora aunque el borrador se borre.
- El Borrador de factura guarda la bandera de resultado incierto para sobrevivir a un reinicio.
- El estado incierto solo lo resuelve una persona: nadie más puede editar ni timbrar ese borrador.
- La búsqueda de respaldo exige que coincidan RFC del emisor y del receptor, total, conceptos y fecha, y solo resuelve cuando hay una única coincidencia; si la factura no aparece o hay ambigüedad, el borrador sigue bloqueado y se contacta a soporte.
- La resolución es idempotente: si el registro de la factura ya existe por su UUID, no se duplica; si la aplicación se reinició a medias, el último intento guardado permite reconstruir el desenlace.
- El cuerpo persistido incluye la fecha de emisión para que el reintento envíe exactamente la misma factura.
- El **Complemento de pago** hereda este mismo mecanismo: el intento persistido distingue si pertenece a un Borrador de factura o a un Pago, y la llave, el reintento y la verificación se comportan igual para ambos.

## Actualización: la recuperación depende del proveedor

La llave de idempotencia no es universal: Factura Digital no la tiene. El dominio consulta las capacidades del **Proveedor de timbrado** guardado en el **Intento de timbrado**. Fiscalapi y el simulado conservan el reintento automático con la misma llave y la búsqueda de respaldo por RFC, total, conceptos y fechas. Factura Digital no reintenta a ciegas ante un resultado incierto: guarda la serie, el folio y el `context.uuid` de un `5034`, resuelve por el UUID si vino, busca por serie y folio en los listados y, solo si no aparece, reenvía una vez con la fecha fija original y el folio explícito. La estrategia completa está en ADR-0009.
