# Coexistencia de proveedores de timbrado con enrutamiento por documento

La aplicación debe poder timbrar con Fiscalapi o con Factura Digital sin perder la posibilidad de operar los documentos ya emitidos. `Timbrado:Provider` sigue siendo una selección global de la máquina, pero solo decide quién timbra los documentos **nuevos**: Factura emitida, Complemento de pago e Intento de timbrado guardan el nombre canónico del **Proveedor de timbrado** que los emitió.

Las operaciones posteriores —descargas, correo, cancelación, consulta de estado y verificación de un intento— se enrutan al proveedor guardado en el documento, aunque el proveedor actual de la máquina sea otro. Un enrutador registrado en `Program.cs` recibe los tres adaptadores (`Fiscalapi`, `Facturadigital`, `Simulado`) y decide por nombre canónico; el dominio depende de `IStampProvider` y de las referencias por documento, no de los adaptadores concretos.

## Considered Options

- **Cambiar todos los documentos al proveedor actual al cambiar la configuración**: descartada. Un documento timbrado en Fiscalapi no puede cancelarse, consultarse ni reenviarse en Factura Digital, y su identificador interno no es el mismo UUID.
- **Guardar el proveedor solo en la configuración global**: descartada. Perdería la trazabilidad al convivir documentos de ambos proveedores y dejaría sin salida las operaciones posteriores.
- **Duplicar tablas o lógica de dominio por proveedor**: descartada. El dominio ya tiene un puerto (`IStampProvider`); la diferencia entre proveedores vive en sus capacidades y en la referencia que cada uno usa.
- **Usar el UUID como único identificador para todos**: descartada. Fiscalapi necesita su id interno para cancelar, enviar correo y consultar; Factura Digital necesita el UUID y, para el estado, también los RFC y el total.

## Consequences

- La Factura emitida, el Complemento de pago y el Intento de timbrado tienen una columna `ProviderName`; la migración marca los existentes como `Fiscalapi`.
- La Factura emitida guarda una copia del RFC del Emisor y el Complemento de pago copia los RFC del Emisor y del Receptor, además de su total `0`, para poder consultar su estado en cualquier proveedor.
- Las cancelaciones, correos, consultas y descargas usan la referencia adecuada de cada proveedor: UUID en Factura Digital e id interno en Fiscalapi.
- Agregar un proveedor nuevo consiste en implementar `IStampProvider`, declarar su nombre canónico en `StampProviderNames` y registrarlo en el enrutador; el dominio no cambia.
- Las operaciones sobre un documento cuyo proveedor ya no está registrado fallan con un mensaje claro en español.
