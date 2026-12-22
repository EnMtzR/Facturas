# El Pago es la entidad y las Facturas son sus documentos relacionados

Una sola transferencia puede liquidar varias **Facturas** `PPD` del mismo **Cliente**, y el SAT lo permite expresamente (RMF 2026, regla 2.7.1.32: un complemento por pago, siempre que corresponda a un mismo receptor). Por eso el **Pago** —fecha, forma de pago, moneda, importe total y número de operación— es el agregado, y cada **Factura** entra como documento relacionado con su **Parcialidad**, saldo anterior, importe pagado y **Saldo insoluto**. El **Complemento de pago** es uno por **Pago**.

## Considered Options

- **Un Pago por Factura (1:1)**: descartada. Obliga a partir una transferencia real en varios complementos, uno por Factura, e inventa un reparto que quien cobró no hizo.
- **Un complemento mensual que agrupe todos los pagos del periodo**: descartada. También la permite el SAT, pero el usuario emite el complemento cuando recibe el pago, no a fin de mes.
- **Permitir varias monedas dentro del mismo Pago** (`MonedaDR` y `EquivalenciaDR` por documento): descartada. El SAT lo admite, pero multiplica las validaciones del complemento; con una sola moneda, `TipoCambioP` y `EquivalenciaDR` valen siempre `1` y desaparecen los errores `CRP20237`, `CRP20238`, `CRP20275` y `CRP20276`.
- **Capturar solo el total y repartirlo automáticamente**: descartada. El reparto lo decide quien cobró, no una regla de prorrateo.

## Consequences

- El Pago necesita su propia pantalla; el detalle de la Factura `PPD` es solo un atajo que abre esa pantalla prellenada.
- El importe pagado por Factura se captura a mano, con el Saldo insoluto como valor por omisión, y la suma debe igualar el total del Pago: no se registran excedentes ni anticipos.
- La **Parcialidad** y el Saldo insoluto son por Factura, no por Pago.
- Los datos del Receptor del complemento se toman del **Cliente vigente**, no de la copia con la que se timbró cada Factura, porque el SAT valida el Receptor contra su padrón (`CFDI40143`, `CFDI40145`, `CFDI40148`). Si el RFC de una Factura no coincide con el del Cliente, el complemento se bloquea: primero habría que sustituir la Factura.
- El SAT no cruza el Receptor del complemento contra el de la factura relacionada, así que la regla del mismo RFC se valida en la aplicación; es el único control que existe.
- Cancelar el complemento devuelve el Saldo insoluto a todas las Facturas relacionadas y deja el Pago en *Complemento cancelado* para reemitirlo.
- No hay sustitución de Facturas (`TipoRelación 04`): corregir un RFC cambiado queda fuera de alcance.
