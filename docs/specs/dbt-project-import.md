# Importação declarativa de projetos dbt

## Escopo P28.18

`DbtProjectImporter.Import(root, target)` lê exclusivamente arquivos do projeto e devolve uma representação imutável. Ele não converte o projeto em `databuildra.yml`, não escreve arquivos, não abre conexões e não resolve valores sensíveis de `profiles.yml`.

O contrato cobre `dbt_project.yml`, o perfil/target selecionado, paths de models/seeds/macros/snapshots/tests, `vars` escalares, tags de projeto, a hierarquia de configurações `+` para models/seeds/snapshots, e todos os arquivos `*.yml` de propriedades fora de `target`. De propriedades são extraídos fontes, tabelas, modelos, tags e declarações de testes `tests`/`data_tests`.

## Segurança e limites

O root, os YAMLs e a árvore de propriedades rejeitam reparse points; cada YAML tem limite de 1 MiB e profundidade de enumeração 32. A importação ignora `target/`. O perfil publicado contém somente nome do target, tipo, schema e database: campos como path, host, usuário e senha não são expostos pela API de importação.

Variáveis e argumentos de testes devem ser escalares. Configurações estruturadas não suportadas falham com `BuildException`; não são silenciosamente reduzidas. Packages, execução de macros, seeds/snapshots físicos e a aplicação destas configurações ao compilador pertencem às etapas P28.19–P28.26.

## Evidência de teste

`DbtProjectImporterTests` cria uma fixture dbt temporária com modelos, schema, source, testes, seeds, macros e snapshots. O teste compara SHA-256 de todos os arquivos antes/depois da importação, verifica target/configuração hierárquica e cobre a falha explícita de `vars` estruturadas. A fixture dbt OSS de referência continua somente leitura e não é alterada.
