# La cancelación se consulta, no se bloquea

Cancelar un CFDI no sigue el patrón del ADR-0004. Un `200` de `CancelAsync` solo significa que el SAT **recibió la solicitud**: la Factura pasa a *Cancelando* y el desenlace puede quedar pendiente de la aceptación del Receptor. Por eso la **Cancelación** guarda su estado, su motivo y su acuse, no bloquea nada y se resuelve preguntando: `GetStatusAsync` es la única fuente del estado final.

## Considered Options

- **Reusar el ADR-0004: intento persistido con llave, reintento único y bloqueo hasta la verificación**: descartada. El riesgo que ese mecanismo evita —duplicar un CFDI— no existe al cancelar: cancelar por UUID es idempotente en el SAT, y el estado bloqueado no tendría otra salida que la misma consulta que se puede hacer siempre.
- **Tratar el `200` como cancelación consumada**: descartada. Miente en los casos que más importan: cuando el SAT difiere la cancelación o cuando el Receptor todavía tiene que aceptarla.
- **Sondear el estado en segundo plano o por webhook**: descartada. La aplicación vive en una PC local sin dirección pública, y Fiscalapi no empuja eventos hacia ella. El refresco ocurre al abrir el detalle o cuando el usuario lo pide.

## Consequences

- El **Estado de la Factura** solo llega a *Cancelada* por la consulta de estado; el diálogo de cancelación no lo escribe.
- El acuse del SAT se persiste al cancelar, porque `GetStatusAsync` no lo vuelve a entregar: si no se guarda, se pierde.
- Un `422` deja la Factura en *Cancelación rechazada* con el mensaje del SAT y no impide volver a intentar la cancelación.
- El estado de un Complemento de pago se resuelve con el mismo mecanismo; es un CFDI tipo `P`.
- Cancelar dos veces es inofensivo; la pantalla simplemente no ofrece la acción cuando ya no aplica.
- La regla de negocio que impide cancelar una Factura con Pagos o Complementos vigentes es independiente de esta decisión y vive con el Complemento de pago.
