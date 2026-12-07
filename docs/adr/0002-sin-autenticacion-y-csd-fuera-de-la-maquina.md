# Sin autenticación local y sin CSD en la máquina

La aplicación corre en la misma PC donde se usa y la opera una sola persona, así que no hay login, ni usuarios, ni roles: toda acción se registra como del sistema. Como corolario, la aplicación **nunca** guarda el CSD ni su contraseña — se suben una vez al panel del **Proveedor de timbrado** y esta máquina no los toca.

## Considered Options

- **Login local con roles `Admin` y `Facturador`**: descartada por ahora. No hay un segundo usuario que distinguir, y el costo no es solo una tabla: es cada pantalla preguntando por permisos.
- **Guardar el CSD en la aplicación y enviarlo en cada petición de timbrado**: descartada. Una PC compartida sin autenticación es el peor lugar posible para la llave privada del emisor; comprometerla permite firmar cualquier documento a nombre de la empresa.
- **Guardar el CSD cifrado con DPAPI**: descartada por la misma razón anterior. El cifrado protege el archivo, no el uso: cualquiera sentado frente a esa PC puede facturar.

## Consequences

- No hay auditoría de quién emitió cada factura.
- Rotar o renovar el CSD es una operación en el panel del proveedor, no en la aplicación.
- La API key del proveedor es la credencial más sensible del sistema y vive en la configuración de esa máquina.
- Si algún día la aplicación se expone en red o la usan varias personas, **la autenticación va primero**: sin ella no se puede seguir agregando funciones que dependan de "quién eres".
