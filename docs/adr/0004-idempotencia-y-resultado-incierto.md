# Idempotencia y resultado incierto

Un timeout o un 5xx al timbrar **no** significa que la factura no se emitió: Fiscalapi puede haber reservado timbre y folio y no los devuelve. Reintentar a ciegas duplica la factura; no reintentar nunca deja ventas sin factura. La aplicación resuelve la duda sin adivinar:

1. Antes de enviar, persiste el **Intento de timbrado** con una llave UUID v4 y el cuerpo exacto de la petición (incluida la fecha de emisión).
2. Ante timeout o 5xx, reintenta **una vez** con la misma llave y el mismo cuerpo. Fiscalapi devuelve el resultado original si ya se timbró.
3. Si el reintento sigue sin confirmar, bloquea el **Borrador de factura** en estado incierto: no se edita ni se vuelve a timbrar.
4. La acción **Verificar resultado** reintenta con la llave original y, si la llave expiró (24 h), busca la factura por RFC del receptor, total y rango de fechas. Si la encuentra, la registra; si no, el borrador sigue bloqueado.
5. Nunca se genera una llave nueva de forma automática para una factura con un intento sin resolver.

## Considered Options

- **Reintentar a ciegas con una llave nueva**: descartada. Es la forma más común de terminar con dos CFDI vigentes por la misma venta.
- **No reintentar nunca y dejar el borrador bloqueado sin verificación**: descartada. Deja al usuario sin salida y no aprovecha que la llave de idempotencia hace seguro el reintento.
- **Esperar un webhook de creación**: descartada. Fiscalapi no emite ese evento.
- **Intentos en memoria**: descartada. Un reinicio de la aplicación perdería la llave y el cuerpo, y la única opción sería adivinar.

## Consequences

- Existe una tabla de Intentos de timbrado con la llave y el cuerpo; la llave es única.
- El Borrador de factura guarda la bandera de resultado incierto para sobrevivir a un reinicio.
- El estado incierto solo lo resuelve una persona: nadie más puede editar ni timbrar ese borrador.
- La búsqueda de respaldo exige que coincidan RFC del receptor, total y fecha; si la factura no aparece, el borrador sigue bloqueado y se contacta a soporte.
- La resolución es idempotente: si el registro de la factura ya existe por su UUID, no se duplica.
- El cuerpo persistido incluye la fecha de emisión para que el reintento envíe exactamente la misma factura.
