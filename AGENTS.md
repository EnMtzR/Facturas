# Facturas

## Idioma y Convenciones de Nomenclatura
- **Comunicación y Documentación:** Responde siempre en español. Todos los documentos en `docs/`, comentarios complejos de negocio y mensajes de error/validación mostrados al usuario en las vistas MVC deben estar en español.
- **Código Fuente (C# / .NET):** Escribe los nombres de clases, interfaces, métodos, variables y propiedades en inglés (ej. `InvoiceService`, `CreateInvoiceAsync`) para mantener consistencia con el ecosistema .NET y el SDK de Fiscalapi.
- **Términos Fiscales:** Conserva los términos oficiales del SAT cuando corresponda (ej. `Rfc`, `Uuid`, `Cfdi`, `RegimenFiscal`, `UsoCfdi`).



## Agent skills

### Issue tracker

Issues and specs live as GitHub issues in `EnMtzR/Facturas`, managed with the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Five canonical roles map 1:1 to their label names: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` at the repo root plus `docs/adr/`. See `docs/agents/domain.md`.


