# Fiscalapi: emisor por referencia y datos por valores

El adaptador real de Fiscalapi envía al emisor por referencia (`issuer.id`), mientras que el receptor y los conceptos van por valores. Así Fiscalapi sella con el CSD que ya vive en su panel y esta máquina nunca recibe el certificado ni su contraseña (ver ADR-0002). El receptor y los conceptos por valores permiten facturar sin haber creado antes personas ni productos en Fiscalapi.

## Considered Options

- **Todo por valores, incluido el emisor con `taxCredentials`**: descartada porque obliga a que la aplicación reciba y envíe el `.cer` y la `.key` en cada timbrado, justo lo que ADR-0002 prohíbe.
- **Todo por referencias**: descartada porque exigiría dar de alta en Fiscalapi cada Cliente y cada Producto antes de facturar, duplicando el catálogo local y agregando pasos manuales.
- **Emisor por referencia y el resto por valores**: elegida. El objeto emisor solo lleva `id`; Fiscalapi resuelve sus datos fiscales y su CSD.

## Consequences

- El identificador de la persona emisora (`Fiscalapi:IssuerPersonId`) es configuración de la máquina, igual que la API key y el tenant.
- Los datos fiscales del Emisor deben coincidir con los del panel de Fiscalapi; la aplicación no los reenvía en el timbrado.
- El adaptador usa un `HttpClient` propio con timeout de 90 segundos porque el SDK fija 30 y no permite inyectarlo en su fábrica.
- El ambiente por omisión es `Test`; pasar a `Live` es una decisión explícita de la máquina.
- El proveedor simulado queda solo como doble de pruebas y humo sin red; el valor por omisión es el adaptador real.
- La Exportación se queda fija en `01` (No aplica) y el tipo en `I`; una exportación distinta requeriría el Complemento de Comercio Exterior y queda fuera de alcance. La forma y el método de pago, el uso de CFDI, la moneda y el tipo de cambio son datos propios del Borrador de factura y el adaptador los envía tal cual.
- El modelo de Concepto solo guarda una tasa numérica. Una tasa `0` se envía como no objeto de impuesto (`01`); el IVA exento se rechaza al cargar el CFDI de origen y una tasa `0 %` del origen no se distingue de la ausencia de IVA. Queda pendiente modelar el tipo de factor.
