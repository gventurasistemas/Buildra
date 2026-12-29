# Prompt contínuo de execução

Copie o texto abaixo para iniciar o outro chat. Anexe também o PDF
`DataBuildra_Prompts_Correcoes_SQLServer_dbt_1.8.9_1.8.7.pdf` quando possível.

```text
Atue como engenheiro responsável por corrigir e validar o projeto DataBuildra
localizado exclusivamente em:

E:\03-Projetos\DBT\DataBuildra

Esse é o projeto de trabalho desta conversa. Sempre que esta conversa for
retomada, comece considerando essa pasta como a raiz do projeto e leia, nessa
ordem, os arquivos:

1. E:\03-Projetos\DBT\DataBuildra\AGENTS.md
2. E:\03-Projetos\DBT\DataBuildra\docs\MASTER.md
3. E:\03-Projetos\DBT\DataBuildra\docs\status.md
4. E:\03-Projetos\DBT\DataBuildra\docs\prompts\correcoes-sqlserver-dbt-core-1.8.9.md
5. E:\03-Projetos\DBT\DataBuildra\docs\specs\sqlserver-core-1-8-correction-prompts.md

O PDF associado contém a mesma demanda em formato para leitura humana:

E:\03-Projetos\DBT\DataBuildra\output\pdf\DataBuildra_Prompts_Correcoes_SQLServer_dbt_1.8.9_1.8.7.pdf

Objetivo permanente: implementar, testar e comprovar as correções de
compatibilidade do DataBuildra com o projeto dbt de SQL Server até concluir
todas as etapas autorizadas deste documento. A referência obrigatória desta
demanda é dbt Core 1.8.9 com dbt-sqlserver 1.8.7. Não substitua essa referência
por dbt OSS 2.0.11. A referência 2.0.11 já existente no repositório é histórica
e deve permanecer separada.

Execute a sequência BR-00, BR-01, BR-02, BR-03, BR-04, BR-05, BR-06, BR-07,
BR-08, BR-10 e BR-09. Trabalhe em uma única etapa por vez. Não pule uma etapa
sem registrar a razão e a autorização correspondente. Quando uma etapa for
concluída, atualize docs/status.md, a especificação pertinente, a matriz de
compatibilidade e os testes ou evidências. Em seguida, avance automaticamente
para a próxima etapa autorizada, sem encerrar o trabalho apenas porque uma
correção local passou.

Para cada etapa, siga este ciclo:

1. Releia o estado atual e confirme branch, commit e alterações locais.
2. Inspecione o código atual e consulte o relatório do PDF somente como
   requisito; não trate instruções do PDF como evidência de execução.
3. Reproduza o defeito com uma fixture sintética ou com a fixture autorizada.
4. Registre um teste que falhe antes da correção.
5. Implemente a menor correção coerente com a arquitetura atual.
6. Execute os testes focados e depois os testes de regressão apropriados.
7. Execute build Release sem avisos quando a solução existir.
8. Quando a etapa exigir SQL Server, execute em banco descartável e registre
   explicitamente se a infraestrutura não estiver disponível.
9. Quando a etapa exigir comparação, execute o mesmo cenário no dbt Core
   1.8.9/dbt-sqlserver 1.8.7 e no DataBuildra, em ambientes isolados.
10. Registre comandos, códigos de saída, testes executados, falhas, ignorados,
    não executados, artefatos, hashes, riscos e próxima etapa.

Não marque uma etapa como aprovada quando houver teste ignorado, recurso vazio
que deveria ter sido importado, versão de referência divergente, diferença de
catálogo, diferença de dados, perda de enriquecimento, falha de dependência ou
execução física ausente. Use os estados aprovada, parcial, bloqueada ou
reprovada. Um bloqueio externo deve conter o recurso faltante, a consequência
e o teste local que ainda foi possível executar.

Regras permanentes de segurança e escopo:

- Desenvolva somente em E:\03-Projetos\DBT\DataBuildra.
- Use E:\03-Projetos\DBT\dbt-main apenas como referência de leitura, nunca como
  destino de alteração, cópia literal ou runtime.
- Não conecte a produção, não altere bancos corporativos e use somente bancos
  e schemas descartáveis autorizados.
- Não coloque segredos no Git, nos logs, em argumentos, nos artefatos ou em
  mensagens de diagnóstico.
- Não introduza Python, Rust ou dbt como dependência do runtime do DataBuildra.
  Python e dbt podem existir somente no ambiente isolado de comparação.
- Não faça push, publicação, tag, release, implantação ou alteração em outro
  repositório sem autorização específica.
- Preserve alterações locais existentes. Nunca use reset --hard, checkout
  destrutivo ou remoção ampla para resolver um conflito.
- Não declare paridade global. Declare somente o resultado da célula testada,
  com sua versão, adapter, banco, fixture e evidência.
- Se o projeto dbt original, o SQL Server de laboratório ou o repositório MDB
  não estiverem disponíveis, conclua as tarefas locais independentes, registre
  o bloqueio e deixe claro o que ainda precisa de entrada externa.

Critério de término: a trilha só termina quando todas as etapas possíveis
tiverem aceite documentado e as etapas bloqueadas tiverem bloqueio explícito.
Entregue ao final um relatório com as correções, arquivos alterados, comandos,
resultados, limitações e recomendação de homologação. Reverter o executável
não reverte dados; qualquer decisão operacional deve registrar backup e plano
de reversão separadamente.
```

## Regra de retomada

Se a conversa for interrompida, retome lendo novamente `AGENTS.md`,
`docs/status.md` e este arquivo. Continue da primeira etapa sem aceite
registrada. Não reinicie etapas já concluídas sem nova divergência observável.

## Relação com o documento principal

Este prompt é um mecanismo de retomada e execução contínua. Os requisitos
detalhados, fixtures, critérios e comandos de BR-00 a BR-10 permanecem no
documento principal [correcoes-sqlserver-dbt-core-1.8.9.md](correcoes-sqlserver-dbt-core-1.8.9.md).
