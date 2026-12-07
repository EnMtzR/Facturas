# Guía de las skills de Matt Pocock

Guía en español de las 40 skills del repositorio [mattpocock/skills](https://github.com/mattpocock/skills): qué hace cada una, cuándo usarla y cómo invocarla.

- **Fuente:** `mattpocock/skills`, commit `fe3b143`
- **Instaladas en este repo:** `.opencode/skills/<nombre>/SKILL.md` (y una copia en `.agents/skills/`)
- **Configuración del repo:** `AGENTS.md` + `docs/agents/` (tracker de GitHub, etiquetas de triage, docs de dominio)
- **Idioma:** las skills están escritas en inglés; tú puedes hablarles en español, pero los artefactos que generan (specs, tickets, ADRs) suelen quedar en inglés salvo que pidas lo contrario.

---

## 1. Qué es una skill y cómo se usa

Una skill es una carpeta con un `SKILL.md`: instrucciones especializadas que el agente carga **solo cuando la tarea encaja**. El archivo tiene un frontmatter con `name` y `description`; esa descripción es lo que el agente ve siempre y lo que decide si carga la skill.

Hay dos tipos:

| Tipo | Cómo se invoca | Cómo se reconoce |
| --- | --- | --- |
| **Invocada por el usuario** | Solo cuando tú la pides por nombre | `disable-model-invocation: true` en el frontmatter |
| **Invocada por el modelo** | Tú la pides **o** el agente la carga solo si la tarea coincide | Sin ese flag |

Las skills se componen: una skill invocada por el usuario puede cargar skills invocadas por el modelo. Por ejemplo, `/grill-with-docs` carga `grilling` + `domain-modeling`; `/implement` carga `tdd` y luego `code-review`. El repo original usa la convención `/nombre` (Claude Code); en OpenCode pides la skill por su nombre y el agente la carga con la herramienta `skill`.

> **No hace falta memorizar nada.** `ask-matt` es un router: le describes tu situación y te dice qué skill o flujo usar.

---

## 2. Mapa general

### Ingeniería

| Skill | Invocación | En una línea |
| --- | --- | --- |
| `ask-matt` | usuario | Router: qué skill encaja con tu situación |
| `grill-with-docs` | usuario | Entrevista que además construye glosario y ADRs |
| `to-spec` | usuario | Convierte la conversación en un spec publicado |
| `to-tickets` | usuario | Divide el plan en tickets con dependencias |
| `implement` | usuario | Implementa un ticket o spec (TDD + review) |
| `implement-spec` | usuario | Implementa todo el spec en paralelo por tickets |
| `wayfinder` | usuario | Mapa de tickets de decisión para esfuerzos enormes |
| `triage` | usuario | Mueve issues externos por roles de triage |
| `improve-codebase-architecture` | usuario | Detecta oportunidades de módulos profundos |
| `retro` | usuario | Retrospectiva del entorno del agente |
| `setup-matt-pocock-skills` | usuario | Configura tracker, labels y docs del repo |
| `prototype` | modelo | Prototipo desechable para resolver una duda |
| `diagnosing-bugs` | modelo | Loop disciplinado para bugs difíciles |
| `tdd` | modelo | Red-green-refactor con tests de calidad |
| `code-review` | modelo | Revisión en dos ejes: Standards + Spec |
| `pr` | modelo | Plantilla del cuerpo de un pull request |
| `research` | modelo | Investiga en fuentes primarias y deja un .md citado |
| `domain-modeling` | modelo | Afina el lenguaje del dominio (glosario + ADRs) |
| `codebase-design` | modelo | Vocabulario de módulos profundos y seams |
| `wizard` | modelo | Script bash guiado para pasos humanos |

### Productividad

| Skill | Invocación | En una línea |
| --- | --- | --- |
| `grill-me` | usuario | Entrevista sin estado (sin repo) |
| `grilling` | modelo | La primitiva de entrevista por rondas |
| `handoff` | usuario | Empaqueta la conversación para otra sesión |
| `teach` | usuario | Enseñanza multi-sesión con workspace propio |
| `to-questionnaire` | usuario | Cuestionario para la persona que tiene la respuesta |
| `wait-what` | usuario | Re-explica el último mensaje en lenguaje simple |
| `writing-for-agents` | modelo | Cómo escribir documentos para agentes |

### En progreso (beta)

| Skill | Invocación | En una línea |
| --- | --- | --- |
| `chief-of-staff` | usuario | Delega en subagentes y mantiene un wiki de memoria |
| `claude-handoff` | usuario | Handoff y lanza un agente en background de Claude |
| `loop-me` | usuario | Diseña specs de workflows personales recurrentes |
| `perfect-docs` | modelo | Objetivo de calidad para una web de documentación |
| `setup-ts-deep-modules` | usuario | dependency-cruiser para paquetes como módulos profundos |
| `software-factory` | usuario | Vocabulario para diseñar una fábrica de agentes |
| `writing-fragments` | usuario | Explora fragmentos de escritura sin estructura |
| `writing-shape` | usuario | Da forma a material bruto párrafo a párrafo |
| `writing-beats` | usuario | Artículo como recorrido de "beats" elegibles |

### Misceláneas

| Skill | Invocación | En una línea |
| --- | --- | --- |
| `git-guardrails-claude-code` | modelo | Bloquea comandos git peligrosos en Claude Code |
| `migrate-to-shoehorn` | modelo | Migra `as` de tests a `@total-typescript/shoehorn` |
| `scaffold-exercises` | modelo | Estructura de ejercicios para cursos |
| `setup-pre-commit` | modelo | Husky + lint-staged + Prettier + typecheck + test |

---

## 3. El flujo principal: de idea a producción

La mayoría del trabajo sigue esta ruta. Las skills de la izquierda producen artefactos; las de la derecha ejecutan.

```text
IDEA
  │
  ▼
/grill-with-docs ────► GLOSSARY.md + ADRs
  │
  ├── ¿necesitas verla funcionar? ──► /prototype (con /handoff de ida y vuelta)
  │
  ▼
¿Es un build de varias sesiones?
  │
  ├── SÍ ──► /to-spec ──► /to-tickets ──► /implement (ticket a ticket)
  │                                        o /implement-spec (todo en paralelo)
  │
  └── NO ──► /implement
  │
  ▼
/tdd + /code-review ──► /pr ──► /retro
```

### Paso a paso

1. **`/grill-with-docs`** — afina la idea con una entrevista implacable. Crea `GLOSSARY.md` y ADRs a medida que se resuelven términos y decisiones. Si no hay repo, usa `/grill-me` (misma entrevista, sin dejar documentos).
2. **`/prototype`** — solo si una pregunta no se puede resolver hablando (un modelo de estado, una UI). El prototipo es desechable, pero la respuesta se incorpora al código real.
3. **`/to-spec`** — sintetiza la conversación en un spec y lo publica como issue con etiqueta `ready-for-agent`. No pregunta nada nuevo.
4. **`/to-tickets`** — corta el spec en tickets "tracer bullet": cada uno atraviesa todas las capas, es verificable por sí solo y declara qué tickets lo bloquean.
5. **`/implement`** — implementa un ticket o spec: acuerda los seams de test, conduce `/tdd`, corre typecheck y tests, hace commit y cierra con `/code-review`. Empieza con contexto limpio para cada ticket.
   - **`/implement-spec`** — alternativa para todo el spec: lee los tickets como grafo, lanza subagentes implementadores en paralelo sobre la frontera lista y mergea todo en una rama de integración.
6. **`/pr`** — da forma al cuerpo del PR: resumen visual mínimo, evidencia antes/después y evaluación de riesgo del merge.
7. **`/retro`** — al terminar (sobre todo si algo salió mal), propone mejoras al **entorno del agente**: punteros de navegación, checks automáticos, estándares de código, tooling.

### Higiene de contexto

Mantén los pasos 1–4 en **una sola ventana de contexto** (no compactes ni limpies hasta después de `/to-tickets`): la entrevista, el spec y los tickets se construyen sobre el mismo razonamiento. Cada `/implement` empieza limpio, leyendo su ticket. Ejecuta `/retro` en la sesión que estás revisando, antes de limpiarla.

---

## 4. Atajos y rampas de entrada

### Algo está roto

**`diagnosing-bugs`** (se carga solo o lo pides). Para bugs que resisten, flakies, regresiones. Se niega a teorizar hasta tener un **loop de feedback apretado** que ya falle con *este* bug: test, script HTTP, CLI, navegador headless, replay, bisección, etc. Luego minimiza, formula hipótesis, instrumenta, corrige y deja un test de regresión.

### Llegan issues y pedidos

**`triage`**. Solo para issues que **tú no creaste**: reportes de bugs, pedidos de features, PRs externos si el tracker lo permite. Mueve cada issue por un estado (`needs-triage` → `needs-info` / `ready-for-agent` / `ready-for-human` / `wontfix`), lo categoriza (`bug` / `enhancement`) y escribe un brief listo para agente. **No triages** los tickets que ya generó `/to-tickets`: esos ya nacen listos.

### Un esfuerzo enorme y nebuloso

**`wayfinder`**. Cuando el camino hasta el destino no se ve y no cabe en una sesión (proyecto greenfield, feature gigante). Crea un **mapa** como issue con tickets de **decisión** (no de construcción) y los resuelve de a uno. Al despejarse, se pasa a `/to-spec`; no construye directamente.

### La base de código se degrada

**`improve-codebase-architecture`**. Úsala cada pocos días o cuando sientas fricción. Escanea los puntos calientes del historial de commits, busca módulos superficiales y oportunidades de "deepening", y presenta un informe HTML visual. Eliges una y se pasa a `/grill-with-docs` como idea nueva.

### No entiendes al agente

**`wait-what`**. En cualquier momento, dentro de cualquier skill. El agente re-explica el último mensaje con contexto, en inglés técnico simplificado (ASD-STE100) y usando el vocabulario de `GLOSSARY.md`.

### La respuesta está en otra persona

**`to-questionnaire`**. No entrevista sobre el tema (no lo dominas); entrevista sobre el **envío**: a quién va, qué necesitas de vuelta. Genera un cuestionario Markdown para llenar de forma asíncrona o en una reunión.

---

## 5. Ingeniería en detalle

### 5.1 Skills que solo invocas tú

#### `ask-matt` — el router
- **Qué hace:** dado tu contexto ("quiero arreglar un bug intermitente", "tengo una idea"), lee las skills y te recomienda el flujo. No ejecuta trabajo.
- **Cuándo:** al empezar algo y no recordar qué usar, o antes de saltarte un paso.
- **Cómo:** describí tu situación en una frase; devuelve la ruta (flujo principal, atajo, o skill suelta).

#### `grill-with-docs` — entrevista + documentación
- **Qué hace:** ejecuta `grilling` (rondas de preguntas con respuesta recomendada) y, en paralelo, `domain-modeling`: crea y afina `GLOSSARY.md` y ADRs en `docs/adr/`.
- **Cuándo:** tienes una idea y un directorio de trabajo. Es la mejor opción siempre que haya un repo donde dejar el rastro.
- **Cómo:** cuéntale la idea. Responde ronda a ronda; acepta la recomendación con un "sí". Termina cuando no quedan decisiones abiertas.

#### `to-spec` — conversación → spec
- **Qué hace:** sintetiza lo ya hablado en un spec (problema, solución, historias de usuario, decisiones de implementación, seams de test) y lo publica en el tracker con `ready-for-agent`.
- **Cuándo:** después de grilling, cuando el trabajo es de varias sesiones.
- **Cómo:** no hay entrevista; asegúrate de que la conversación tenga el contexto. Antes de publicar, confirma contigo los seams propuestos.
- **Salida:** issue de GitHub (o el tracker configurado).

#### `to-tickets` — spec → tickets
- **Qué hace:** divide plan/spec/conversación en tickets verticales, cada uno con sus **blocking edges** (dependencias). En GitHub usa links nativos de bloqueo; en local, líneas de texto.
- **Cuándo:** después de `/to-spec`, o para cualquier plan que quieras ejecutar por partes.
- **Cómo:** propone la lista numerada de tickets y la somete a tu revisión antes de publicar.
- **Regla clave:** un ticket sin bloqueadores puede empezar ya; los demás esperan.

#### `implement` — construir
- **Qué hace:** implementa el trabajo de un ticket o spec. Acuerda seams, conduce `tdd` por rebanadas, corre typecheck/tests con frecuencia y la suite completa al final, commitea, y cierra con `code-review`.
- **Cuándo:** un ticket concreto, o un build corto que cabe en la sesión.
- **Cómo:** pasa la referencia del ticket (`#123`, ruta del spec). Si es ambigua, pregunta.

#### `implement-spec` — construir todo en paralelo
- **Qué hace:** trata los tickets como un **grafo de tareas**. Crea una rama de integración, lanza subagentes implementadores en worktrees separados sobre la frontera lista, mergea con subagentes merger y termina con un `code-review` global.
- **Cuándo:** ya tienes spec + tickets y prefieres orquestar en vez de conducir ticket a ticket.
- **Cómo:** necesita el spec y el tracker configurados. Es el flujo más concurrente y el más exigente en aislamiento de worktrees.

#### `wayfinder` — planificar lo impensable
- **Qué hace:** crea un issue-mapa (`wayfinder:map`) con tickets hijos de decisión. Cada uno resuelve una pregunta; el mapa indexa las decisiones tomadas. Al vaciarse la frontera, el camino está claro.
- **Cuándo:** esfuerzos que no caben en una sesión y aún tienen niebla. No para features bien acotadas.
- **Cómo:** define el **destino** primero. Trabaja los tickets por nombre, no por número. Al final, encadena a `/to-spec`.

#### `triage` — clasificar lo que llega
- **Qué hace:** máquina de estados de roles de triage, con categoría (`bug`/`enhancement`). Verifica, grilla si falta información y escribe un brief durable para el agente.
- **Cuándo:** bandeja de entrada de issues/PRs externos.
- **Cómo:** requiere las etiquetas configuradas (`docs/agents/triage-labels.md`). Todo comentario que publique lleva el aviso de que fue generado por IA.

#### `improve-codebase-architecture` — mantenimiento arquitectónico
- **Qué hace:** explora los puntos calientes, aplica el **test de borrado** y detecta módulos superficiales. Genera un HTML autocontenido en el directorio temporal (Tailwind + Mermaid) con candidatos antes/después. Luego te grilla sobre el que elijas.
- **Cuándo:** cada pocos días, o cuando una zona duela. YAGNI: prioriza lo que cambia seguido.
- **Cómo:** pide un informe; ábrelo; elige un candidato; el resultado se convierte en idea para `/grill-with-docs`.

#### `retro` — mejorar el entorno, no el código
- **Qué hace:** revisa la sesión (logs) y propone cambios al entorno del agente: navegación, checks automáticos, estándares de código, `AGENTS.md`, tooling, economía de herramientas.
- **Cuándo:** al cerrar un build, sobre todo uno que se torció; antes de limpiar el contexto.
- **Regla:** lo mecánico se convierte en check determinista; lo que requiere juicio, en estándar de revisión.

#### `setup-matt-pocock-skills` — configuración inicial
- **Qué hace:** detecta el repo, pregunta tracker, etiquetas de triage y layout de docs de dominio, y escribe `docs/agents/*.md` + el bloque `## Agent skills` en `AGENTS.md`/`CLAUDE.md`.
- **Cuándo:** una vez por repo, antes del primer flujo de ingeniería. **Ya está ejecutada en este repo.**

### 5.2 Skills que el agente carga solo

#### `prototype` — código desechable para responder una pregunta
- **Qué hace:** elige rama según la duda: **lógica/estado** → un HTML autocontenido con botones y recorridos guiados; **UI** → varias variantes radicalmente distintas en una ruta, conmutables por query param.
- **Cuándo:** una pregunta de diseño no se resuelve en papel. No es producción: sin tests, sin persistencia, sin pulido.
- **Cómo:** invócala con la pregunta. Al terminar, la decisión validada se incorpora al código y el prototipo se guarda como fuente primaria en una rama `prototype/...`.

#### `diagnosing-bugs` — el loop de diagnóstico
- **Qué hace:** fase 1, construir un loop de feedback que falle con el bug (la fase importante); luego minimizar, hipotetizar, instrumentar, corregir y test de regresión.
- **Cuándo:** bug difícil, flaky, regresión, lentitud. Si el primer vistazo lo resuelve, no la necesitas.
- **Cómo:** dile "diagnostica esto" o describe el fallo. Redacta secretos antes de mostrar comandos y outputs.

#### `tdd` — test-first de verdad
- **Qué hace:** red-green-refactor en rebanadas verticales. Define seams antes de escribir tests, prohíbe tests acoplados a implementación, tautológicos y el "horizontal slicing".
- **Cuándo:** construir una conducta concreta o arreglar un bug con test de regresión.
- **Cómo:** el agente la carga al pedir TDD o la conduce `implement`. Acuerda los seams primero.

#### `code-review` — dos ejes en paralelo
- **Qué hace:** revisa el diff desde un punto fijo (`git diff <punto>...HEAD`) con dos subagentes independientes: **Standards** (estándares documentados del repo + baseline de smells de Fowler) y **Spec** (¿implementa fielmente el issue/spec?). Reporta lado a lado.
- **Cuándo:** revisar una rama, un PR o trabajo en curso. "Revisa desde main".
- **Cómo:** indica el punto fijo y, si existe, el spec. Requiere el tracker configurado para encontrar el issue.

#### `pr` — el cuerpo del pull request
- **Qué hace:** plantilla fija: `## Summary` (el visual más pequeño que aclara el cambio), `## Evidence` (antes/después), `## Merge Danger` (puerta de una o dos direcciones + blast radius).
- **Cuándo:** al escribir un PR. El agente la carga automáticamente cuando redacta uno.
- **Cómo:** no suele invocarse a mano; si quieres, pídele "arma el PR con la skill pr".

#### `research` — delegar la lectura
- **Qué hace:** lanza un agente en background que investiga contra **fuentes primarias** (docs oficiales, código, specs), y deja un Markdown con cada afirmación citada.
- **Cuándo:** necesitas datos de una API, comparar enfoques, o quieres seguir trabajando mientras alguien lee.
- **Cómo:** plantea la pregunta. El archivo resultante se lleva a `/grill-with-docs`.

#### `domain-modeling` — el lenguaje del proyecto
- **Qué hace:** disciplina activa: reta términos contra el glosario, inventa escenarios límite, y escribe `GLOSSARY.md` y ADRs en el momento en que cristaliza una decisión. Crea archivos solo cuando hay algo que escribir.
- **Cuándo:** discutir terminología, ambigüedad ("account" haciendo tres trabajos), o registrar una decisión difícil de revertir.
- **Cómo:** invócala o deja que `grill-with-docs` la cargue. En repos multi-contexto sigue `GLOSSARY-MAP.md`.

#### `codebase-design` — vocabulario de módulos profundos
- **Qué hace:** fuente única de los términos **módulo**, **interfaz**, **profundidad**, **seam**, **adapter**, **leverage**, **locality**, con principios como el test de borrado y "la interfaz es la superficie de test".
- **Cuándo:** diseñar o mejorar la interfaz de un módulo, decidir dónde va un seam, hacer código testeable o navegable por agentes.
- **Cómo:** es una referencia, no un proceso. `tdd` e `improve-codebase-architecture` la cargan cuando necesitan el vocabulario.

#### `wizard` — guiar a un humano paso a paso
- **Qué hace:** genera un script bash interactivo que abre URLs, dice exactamente qué clicar y copiar, captura valores, los escribe en `.env` o GitHub secrets y confirma cada etapa. La UX ya está resuelta en `template.sh`; solo se escriben las etapas.
- **Cuándo:** pasos que **solo un humano** puede hacer: provisionar infraestructura, credenciales, un dashboard de terceros, una migración única.
- **Cómo:** no lo ejecutes de punta a punta; verifícalo estáticamente (`bash -n`, `shellcheck`). Es efímero salvo que quieras conservarlo en `scripts/`.

---

## 6. Productividad en detalle

#### `grill-me` — entrevista sin estado
- **Qué hace:** la misma entrevista que `grill-with-docs`, pero no guarda nada ni crea glosario.
- **Cuándo:** fuera de un directorio de trabajo: afinar un plan, un diseño o un texto.
- **Cómo:** si estás en un repo, usa `grill-with-docs`; es estrictamente mejor porque deja rastro.

#### `grilling` — la primitiva
- **Qué hace:** entrevista por **rondas** sobre un árbol de decisiones. La **frontera** son las preguntas cuyos prerrequisitos ya están resueltos; se preguntan todas juntas, numeradas y con respuesta recomendada. Los hechos los busca el agente; las decisiones las tomas tú.
- **Cuándo:** directamente, solo si quieres la entrevista sin envoltorio. La usan `grill-me`, `grill-with-docs`, `triage`, `wayfinder` e `improve-codebase-architecture`.

#### `handoff` — pasar la posta
- **Qué hace:** compacta la conversación en un documento Markdown en el directorio temporal, con una sección de "skills sugeridas", sin duplicar artefactos (referencia specs, issues, commits) y redactando datos sensibles.
- **Cuándo:** cambiar de harness, de directorio, de colega, o bifurcar una tarea a mitad de fase. No es la opción por defecto para seguir en la misma sesión (para eso: continuar, `/compact` o subagente).
- **Cómo:** indícale en qué se enfocará la próxima sesión (argumento opcional).

#### `teach` — aprender en varias sesiones
- **Qué hace:** convierte el directorio actual en un workspace de aprendizaje: `MISSION.md`, `RESOURCES.md`, `reference/*.html`, `learning-records/*.md`, `lessons/*.html`, `assets/`. Diseña lecciones interactivas y prioriza retención a largo plazo (recall, espaciado, intercalado).
- **Cuándo:** quieres aprender un tema o habilidad a lo largo de varias sesiones, no una respuesta puntual.
- **Cómo:** dile qué quieres aprender. La primera fase se centra en conseguir recursos de alta calidad.

#### `to-questionnaire` — preguntarle a quien sabe
- **Qué hace:** genera un cuestionario Markdown para otra persona, con contexto, instrucciones y preguntas ordenadas por importancia. Entrevista solo el **envío** (destinatario y qué necesitas), no el tema.
- **Cuándo:** la decisión depende de conocimiento que no tienes ni está en el código.
- **Salida:** `to-questionnaire-<slug>.md` en el directorio actual.

#### `wait-what` — "no entendí"
- **Qué hace:** obliga al agente a re-explicar su último mensaje con contexto, en inglés técnico simplificado y con el vocabulario del glosario.
- **Cuándo:** en cualquier momento, dentro de cualquier skill. Es el correctivo; la cura preventiva es `grill-with-docs`.

#### `writing-for-agents` — escribir para agentes
- **Qué hace:** referencia para escribir skills, `AGENTS.md`/`CLAUDE.md` y docs que un agente alcanza por puntero: context pointers, las dos cargas (contexto vs cognición), jerarquía de información, divulgación progresiva, criterios de completitud.
- **Cuándo:** crear o editar una skill o un archivo de steering. `retro` la carga para escribir sus recomendaciones.

---

## 7. Skills en progreso (beta)

> El repo las marca como beta: no vienen en el plugin, no tienen página de docs y pueden cambiar o desaparecer. Aquí están instaladas.

#### `chief-of-staff` — delegar y recordar
- **Qué hace:** actúa como jefe de gabinete: delega cada tarea a un subagente con contexto limpio y mantiene un **wiki** de páginas Markdown enlazadas con `index.md`. El wiki es un registro histórico: cada afirmación lleva fecha y, si habla de código, el commit en que era cierta.
- **Cuándo:** trabajo largo con muchas tareas delegables, donde quieres que la memoria sobreviva a la sesión.
- **Cómo:** pídele que delegue; él briefea con punteros (wiki, issues, commits) en vez de repetir contenido.

#### `claude-handoff` — handoff a un agente en background
- **Qué hace:** escribe el resumen de handoff y lanza `claude --bg --name "<nombre>"` con ese archivo como prompt.
- **Cuándo:** usas Claude Code y quieres que otro agente continúe de inmediato sin ocupar tu sesión.
- **Nota:** depende del CLI `claude`; en OpenCode no aplica igual.

#### `loop-me` — diseñar workflows personales
- **Qué hace:** sesión de grilling con un solo output: specs de **workflows** recurrentes de tu vida (carrera, semana, mañana). Usa vocabulario de *trigger*, *checkpoint*, *push right*, *brief*; los specs viven en `workflows/*.md` y las notas en `NOTES.md`.
- **Cuándo:** quieres automatizar o delegar un patrón que se repite. También puede proponerte loops que no habías notado.

#### `perfect-docs` — el estándar de una web de docs
- **Qué hace:** define el estado objetivo de la documentación de una librería: quick starts por modo de uso, **Learn** (conceptos en orden del grafo de aprendizaje), **Guides** (una tarea por guía), **Reference** (una entrada por export). Un hecho, un hogar; todo lo demás enlaza. Incluye checks automáticos y redirects.
- **Cuándo:** escribir, reestructurar o auditar un sitio de docs; decidir dónde va cada pieza.

#### `setup-ts-deep-modules` — paquetes como módulos profundos
- **Qué hace:** instala `dependency-cruiser` con cuatro reglas: solo se importan los entry points del paquete, dentro del paquete hay libertad, los tests también entran por entry points, y no hay ciclos. Implementación en `lib/`, tests en `tests/`.
- **Cuándo:** repo TypeScript con varios paquetes y quieres una frontera pública real.

#### `software-factory` — vocabulario de fábricas de agentes
- **Qué hace:** lenguaje compartido para diseñar un sistema de agentes que convierte tickets, PRs y agendas en código mergeado: **task**, **trigger**, **run**, **runner**, **ticket tracker**, **ticket source**, **git host**, **orchestrator**, **observability platform**.
- **Cuándo:** diseñar o discutir una fábrica de software con agentes. Se usa junto a una sesión de grilling.

#### `writing-fragments` — explorar
- **Qué hace:** grilling que extrae **fragmentos** heterogéneos (frases, anécdotas, medias ideas, citas, leading words) y los acumula en un único Markdown, sin estructura.
- **Cuándo:** empiezas un artículo y aún no sabes qué vas a decir.

#### `writing-shape` — dar forma
- **Qué hace:** toma el archivo de material bruto y construye un artículo aparte, párrafo a párrafo, eligiendo y defendiendo el formato de cada bloque. No edita el material original.
- **Cuándo:** ya tienes la pila de material y quieres convertirla en artículo.

#### `writing-beats` — recorrido de beats
- **Qué hace:** recorrido "elige tu propia aventura": propone 2–3 beats iniciales, escribes solo uno, y luego ofrece los siguientes. Cada beat solo puede apoyarse en conceptos ya "grounded".
- **Cuándo:** quieres una narrativa con decisiones de rumbo frecuentes, en vez de una estructura fija.

---

## 8. Misceláneas

#### `git-guardrails-claude-code`
- **Qué hace:** instala un hook `PreToolUse` de Claude Code que bloquea `git push`, `git reset --hard`, `git clean -f`, `git branch -D`, `git checkout .` y `git restore .`.
- **Cuándo:** quieres evitar que un agente haga operaciones git destructivas.
- **Cómo:** pregunta si el alcance es el proyecto (`.claude/settings.json`) o global (`~/.claude/settings.json`).

#### `migrate-to-shoehorn`
- **Qué hace:** reemplaza aserciones `as` en tests por `@total-typescript/shoehorn`, que permite pasar datos parciales manteniendo TypeScript contento. Solo para código de test.
- **Cuándo:** tests llenos de `as` o `as unknown as`.

#### `scaffold-exercises`
- **Qué hace:** crea la estructura de ejercicios de un curso (`XX-section/XX.YY-exercise/{problem,solution,explainer}`) con readmes válidos que pasan el lint de `ai-hero-cli`.
- **Cuándo:** eres autor de cursos y usas ese tooling. Muy específica de Matt.

#### `setup-pre-commit`
- **Qué hace:** configura Husky + lint-staged + Prettier + typecheck + tests en el hook de pre-commit, detectando el package manager.
- **Cuándo:**repo JS/TS sin guardarraíles de commit. `retro` suele recomendar esto.

---

## 9. Recetas por escenario

| Si quieres… | Usa… |
| --- | --- |
| Convertir una idea en un plan sólido | `/grill-with-docs` (o `/grill-me` sin repo) |
| Ver si un modelo de estado o una UI funciona | `/prototype` |
| Publicar un spec | `/to-spec` |
| Partir el trabajo en tickets ejecutables | `/to-tickets` |
| Construir un ticket | `/implement` |
| Construir todo un spec en paralelo | `/implement-spec` |
| Arreglar un bug difícil | `diagnosing-bugs` |
| Revisar una rama antes de mergear | `code-review` |
| Escribir el cuerpo de un PR | `pr` (automática) |
| Clasificar issues entrantes | `/triage` |
| Planificar algo enorme y nebuloso | `/wayfinder` |
| Mejorar la arquitectura cada pocos días | `/improve-codebase-architecture` |
| Investigar una API o un tema | `research` |
| Entender el dominio y fijar vocabulario | `domain-modeling` + `GLOSSARY.md` |
| Pasar el trabajo a otra sesión/agente | `/handoff` |
| Preguntarle a un experto que no eres tú | `/to-questionnaire` |
| Aprender un tema en varias sesiones | `/teach` |
| Guiar a un humano por credenciales/CI | `wizard` |
| No entendiste al agente | `/wait-what` |
| Mejorar el entorno tras una sesión | `/retro` |
| Escribir un artículo | `writing-fragments` → `writing-shape` |
| Diseñar una fábrica de agentes | `software-factory` + grilling |
| Configurar el repo por primera vez | `/setup-matt-pocock-skills` |

---

## 10. Configuración de este repo

Ya está hecho:

- `AGENTS.md` con el bloque `## Agent skills`.
- `docs/agents/issue-tracker.md` → GitHub Issues (`EnMtzR/Facturas`, vía `gh`).
- `docs/agents/triage-labels.md` → `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`.
- `docs/agents/domain.md` → single-context: `GLOSSARY.md` + `docs/adr/`.
- Etiquetas creadas en GitHub.

Para que las skills de ingeniería funcionen necesitas:

- `gh` autenticado y con acceso al repo (ya lo está).
- Un `GLOSSARY.md` cuando aparezca el primer término; no hace falta crearlo vacío.
- `docs/adr/` cuando se registre la primera decisión.

---

## 11. Notas y limitaciones

- **No todas aplican a este repo.** `scaffold-exercises`, `migrate-to-shoehorn`, `setup-ts-deep-modules` y `perfect-docs` asumen proyectos concretos (cursos, TypeScript, librerías). Ignóralas hasta que el repo tenga ese shape.
- **Las skills "en progreso" son beta.** Pueden cambiar sin aviso; el repo original no las incluye en el plugin.
- **Idioma.** Las instrucciones están en inglés. Puedes pedir que los artefactos se escriban en español, pero las skills asumen términos como *spec*, *ticket*, *seam*, *tracer bullet*; mezclar idiomas puede degradar la consistencia del glosario.
- **El agente no siempre elige bien.** Si una skill invocada por el modelo no se activa, pídela explícitamente por nombre. Si una invocada por el usuario no aparece como comando, en OpenCode basta con nombrarla en tu mensaje.
- **Cada skill es editable.** Son archivos en `.opencode/skills/`; puedes adaptarlas a tu gusto. Ten en cuenta que `skills-lock.json` registra el hash de origen: si las editas, una actualización futura puede sobrescribirlas.
