# Demanda documental: correções SQL Server com dbt Core 1.8

Data: 29/12/2026. Estado: documento preparado; correções não iniciadas.

## Pedido e escopo

Preparar prompts para execução em outro chat, adaptando o relatório de 15
imagens em CodigosTi.zip ao diagnóstico local e fixando dbt Core 1.8.9 e
dbt-sqlserver 1.8.7 como referência específica. Não alterar o runtime do
DataBuildra nem instalar/executar a nova referência nesta demanda.

## Entregáveis

- Fonte editável: [prompts](../prompts/correcoes-sqlserver-dbt-core-1.8.9.md).
- Prompt contínuo para o outro chat: [PROMPT_CONTINUO_CORRECOES_DBT_SQLSERVER.md](../prompts/PROMPT_CONTINUO_CORRECOES_DBT_SQLSERVER.md).
- PDF único desta demanda: [documento](../../output/pdf/DataBuildra_Prompts_Correcoes_SQLServer_dbt_1.8.9_1.8.7.pdf), 18 páginas.
- Gerador: [script](../../scripts/create_sqlserver_correction_prompts_pdf.py),
  usando ReportLab e fontes TrueType; aceita diretório de fontes por argumento.

## Decisões

Preservados os IDs BR-00 a BR-10, com sequência recomendada BR-00 a BR-08,
BR-10 e BR-09. A referência 1.8.9/1.8.7 será adicional e isolada; evidências
históricas dbt OSS 2.0.11 continuam separadas. Metadados oficiais PyPI
confirmam as versões e a faixa dbt-core 1.8.x aceita pelo adapter, incluindo
sua dependência dbt-fabric 1.8.x. A dupla não foi instalada ou homologada.

Incluídos o diagnóstico reproduzido, inventário esperado, contrato comum,
prompt de abertura, comandos de preparação futura, identificação por versão
e hashes dos wheels, dependências, testes e aceite por etapa. O texto
distingue evidência local, física e bilateral e não considera o ZIP como
projeto original disponível.

## Verificação documental

PDF gerado com ReportLab, reaberto com pypdf e renderizado com pdftoppm
(Poppler), 100 dpi. Todas as 18 páginas inspecionadas visualmente: texto
legível, tabelas e blocos sem cortes ou sobreposição. A validação verifica
pins, hashes, IDs, links e sintaxe PowerShell sem executar os comandos do
documento. Testes do produto não foram reexecutados nesta demanda
documental; os resultados de build e 18 testes citados pertencem ao
diagnóstico anterior, identificado no documento.

## Limites e próxima ação

Ainda faltam o projeto dbt original, laboratório SQL Server e, para BR-09,
o repositório MDB incluído no escopo. Nenhuma mudança de compatibilidade é
declarada. Próxima ação do outro chat: BR-00 conforme instrução do usuário.
