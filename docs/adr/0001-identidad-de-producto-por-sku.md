# Identidad de producto por SKU

Un **Producto** se identifica por el `NoIdentificacion` de su **Concepto** de origen, normalizado (sin espacios en los extremos, en mayúsculas, sin espacios dobles), y no por su `ClaveProdServ`. La clave SAT describe una categoría, no un artículo: en `samples/FACT-LM-109359.xml`, 13 conceptos distintos comparten solo 6 claves — cuatro mezcladoras diferentes bajo `23241615` y tres más bajo `30181804`. Identificar por clave colapsaría el catálogo y haría que una exclusión retirara categorías completas en lugar de artículos concretos.

## Considered Options

- **`ClaveProdServ` como llave única**: descartada por la colisión anterior. Bloquear `23241615` no quitaría una mezcladora, quitaría las cuatro.
- **`ClaveProdServ` + descripción normalizada**: descartada porque la descripción cambia entre proveedores, entre ediciones del mismo proveedor y en el uso de mayúsculas.
- **SKU único por proveedor**: descartada como llave compuesta; se conserva el proveedor como dato del producto, no como parte de su identidad.

## Consequences

- Un mismo artículo comprado a dos proveedores con SKU distinto aparece como dos **Productos**. Es el precio de usar el código del proveedor.
- La **Lista negra** se mantiene por SKU, así que cada proveedor nuevo obliga a dar de alta sus propios códigos de exclusión.
- Cuando el `NoIdentificacion` viene vacío (CFDI mal capturado), el producto se identifica por clave de producto SAT + clave de unidad + descripción normalizada. Si esa llave compuesta excede el límite de 100 caracteres del SKU, se acorta con un hash SHA-256 estable de la llave completa, para conservar la identidad determinista sin colisiones por truncamiento.
