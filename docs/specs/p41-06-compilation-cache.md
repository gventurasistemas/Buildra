# P41.06 — cache de compilação

Foi implementado `CompilationCache`, cache em memória concorrente e limitado,
indexado por SHA-256 de adapter, projeto, modelos, SQL, materialização e fontes.
Alterações de SQL geram nova chave; a capacidade é limitada por entrada e não
são persistidos segredos ou efeitos de banco.

`CompilationCacheTests` passou 2/2 em Release, cobrindo reutilização,
invalidação por conteúdo e limite de capacidade. `CompilationSession` agora usa
o cache compartilhado, limitado a 32 entradas, somente para compilações offline
sem efeitos de runtime; sessões com catálogo deferido ou planejamento físico
continuam sem cache. Os testes de sessão/cache passaram 3/3 em Release.
Invalidação transitiva de macros/YAML ainda está pendente.

`CompilationCacheTests` passou 3/3 em Release, incluindo leitores concorrentes
em 32 tarefas e limite de capacidade.

Com a inclusão do caso de fingerprint de configuração, a suíte passou 4/4,
comprovando invalidação quando o YAML muda mesmo mantendo o projeto e o SQL.

A chave aceita `dependencyFingerprint` opcional, permitindo ao loader invalidar
macros/YAML sem persistir conteúdo sensível. `DbtMacroRegistry` agora expõe um
fingerprint SHA-256 determinístico dos templates ordenados; sessões com opções
Jinja continuam fora do cache offline até o loader fornecer esse fingerprint.
O `CompilationSession` inclui esse fingerprint na chave e preserva as opções
Jinja na fábrica do plano; os testes de sessão/cache passaram 4/4 em Release.
`DbtProjectLoader` agora calcula fingerprint SHA-256 determinístico dos YAML de
configuração e o propaga à sessão; alterações de configuração invalidam a chave.
