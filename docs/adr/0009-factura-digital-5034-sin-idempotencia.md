# Factura Digital: `5034` sin llave de idempotencia y recuperación provisional

Factura Digital no ofrece llave de idempotencia. Reintentar el mismo cuerpo con `Folio: "AUTO"` o `Fecha: "AUTO"` puede producir otro CFDI. Por eso el dominio consulta `StampProviderCapabilities.SupportsIdempotentRetry`: Fiscalapi y el simulado conservan el reintento automático y la búsqueda de ADR-0004; con Factura Digital no se reintenta automáticamente ante un resultado incierto.

`Folio: "AUTO"` es exclusivo de Factura Digital; Fiscalapi conserva su llave de idempotencia y folio automático, y el simulado no cambia. El primer envío a Factura Digital manda `Folio: "AUTO"` y una `Fecha` fija que ya vive en el **Intento de timbrado**. Como la API toma `Emisor.Rfc` y `Emisor.Nombre` de la cuenta dueña de la llave, el adaptador no los envía y la aplicación no guarda ni compara un RFC de cuenta.

Ante un `5034` —el CFDI pudo haberse timbrado sin respuesta legible— se guardan en el Intento la `Serie`, el `Folio` y `context.uuid` si vienen. La **Verificación** sigue este orden:

1. Si viene `context.uuid`, resolver como timbrada.
2. Si no, buscar por serie y folio en los listados del proveedor; solo resuelve si hay una única coincidencia.
3. Si no aparece, reenviar con la misma `Fecha` fija y el `Folio` explícito reportado por el `5034` (nunca `AUTO`), para que un CFDI ya timbrado responda `timbre_previo` con su UUID y uno no timbrado se timbre una sola vez.
4. Si el `5034` no trae serie ni folio, el Borrador de factura o el Pago queda bloqueado sin reenvío.

Esta estrategia de recuperación es **provisional hasta validarla contra Factura Digital Sandbox**. Si el reenvío con folio explícito se comporta distinto de lo documentado, se presentan los resultados antes de fijar esa parte.

## Otras decisiones del adaptador

- Los errores de Factura Digital llegan con HTTP 400 y el desenlace real en `code`. `5034` es incierto; `5037` y `5040` son rechazos que no enviaron nada y permiten un reintento deliberado; `4290` no se reintenta; `timbre_previo` se trata como timbrado exitoso con el UUID de `context.uuid`; los rechazos `400`/SAT y `501`, `601`, `602`, `625`, `706`, `702` se muestran en español.
- Al timbrar se guarda localmente el XML (`cfdi.XmlBase64`) y se descarga el PDF del enlace devuelto, como columnas BLOB nullable (`XmlContent`, `PdfContent`) en Facturas emitidas y Complementos de pago. El timbrado es exitoso aunque el PDF no se pueda descargar; se conserva al menos el XML. `docs/consultar` no documenta descarga por UUID posterior al timbrado, así que sin copia local el botón de descarga explica que el archivo no se guardó.
- La cancelación envía `UUID`, `MOTIVO` y `FOLIOSUSTITUCION` (solo motivo `01`) como encabezados; lee `code` y `acuse` aunque el HTTP sea 200. El correo envía `UUID` y `RECIPIENT`. La consulta de estado usa `GET /validator/cfdi` con UUID, RFC del emisor, RFC del receptor y total sin separador de miles; los listados no sustituyen esa consulta.
- La configuración vive en la sección `Facturadigital` de la máquina: `ApiKey`, `Environment` (`Sandbox` por omisión; `Produccion` es explícito) y `TimeoutSeconds` (180 por omisión, mínimo 150). Cada ambiente tiene su cuenta y su llave.
