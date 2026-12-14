# P28.25 — DAG, seleção e execução paralela

## REA inicial

`DependencyGraph` cria índices estáveis de pais/filhos e detecta ciclos. O
`ExecutionEngine` agenda nós prontos em ordem estável, limita tarefas por
`MaxParallelism`, marca descendentes bloqueados, mantém independentes em caso
de falha, aplica fail-fast aos pendentes e propaga cancelamento/timeout.

Ainda não existe um resolvedor de seleção no módulo Graph: a CLI recebe
`--select`, mas a semântica de nome, path, tag, ancestrais, descendentes,
união, interseção e exclusão não está centralizada nem testada no grafo. A
etapa permanece aberta até essa resolução e a política para relações externas
em execução parcial serem implementadas e validadas.

## Contrato implementado

- O CLI resolve nome, `fqn:`, `path:` e `tag:`; vários `--select` formam união
  e vírgula forma interseção. `+modelo` expande ancestrais e `modelo+` expande
  descendentes. Um selector vazio ou sem correspondência falha explicitamente.
- A execução parcial fecha ancestrais transitivamente por padrão, para que o
  Engine receba um grafo executável. Excluir um ancestral necessário falha antes
  de abrir qualquer adapter; relações externas ainda não são assumidas como
  existentes sem contrato de catálogo.
- `NativeExecutionPlanner` mantém o contrato tipado para name/FQN/path/tag/type/
  package, união/interseção/exclusão e política explícita de dependências.
- Testes cobrem diamante e determinismo no Graph/Planner, limite real de
  paralelismo, skip de descendente, independentes, fail-fast, timeout e
  cancelamento no Engine, além do fluxo CLI externo.
