# P41.38 — gate integral reproduzível

No estado atual da árvore, o gate foi executado nesta ordem:

1. `dotnet restore DataBuildra.slnx -p:RestoreLockedMode=true --ignore-failed-sources` — aprovado.
2. `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror -m:1` — 0 avisos/0 erros.
3. Gate de testes com dbt OSS 2.0.11, MiniJinja 2.5.0 e PostgreSQL 17 físico — 402/402, zero ignorados (282 motor/integração, 11 dbt diferencial, 14 MiniJinja diferencial, 79 Jinja, 16 Jinja.Dbt).
4. `docker compose build api worker scheduler web` e `docker compose up -d metadata api worker scheduler web` — imagens reconstruídas; Angular 260,74 kB; API `/health/live` 200, `/health/ready` 200 e Web `/health` 200.

O primeiro ensaio Docker falhou por uma regressão de configuração Angular
(`karmaConfig` no alvo `build`); o campo foi movido para o alvo `test`, o build
local e a imagem foram reexecutados com sucesso. A falha não foi ocultada.

Não foram executados testes de instalação em uma máquina Windows/Linux limpa
nem assinatura externa; esses limites permanecem no relatório final. O stack
Docker continua local e descartável; não houve publicação, push ou tag.

## Reexecução complementar — 16/12/2026

Restore locked/build 0 avisos e 0 erros/testes 402/402, zero ignorados,
reexecutados. TRX e logs em `target/p41-go/`. Instalação isolada do pacote
aprovada no host Windows e container Linux. Esses ensaios não comprovam
máquinas independentes nem assinatura. Consulte `p41-go-followup.md`.

O complemento identificou Worker encerrando em volume vazio por migrações
não aplicadas. Compose passou a inicializar as cinco migrações existentes em
bancos novos e o smoke passou a verificar os cinco serviços, além dos HTTP.
Detalhes e logs estão em `p41-go-followup.md`.
