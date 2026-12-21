from pathlib import Path
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import getSampleStyleSheet, ParagraphStyle
from reportlab.lib.enums import TA_CENTER
from reportlab.lib.units import mm
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, PageBreak
from reportlab.lib import colors

out = Path('output/pdf')
out.mkdir(parents=True, exist_ok=True)
pdf = out / 'prompts-implementacao-paridade-dbt-buildra.pdf'
styles = getSampleStyleSheet()
styles.add(ParagraphStyle(name='Center', parent=styles['Title'], alignment=TA_CENTER, fontSize=20, leading=25))
styles.add(ParagraphStyle(name='Prompt', parent=styles['BodyText'], backColor=colors.HexColor('#F1F5F9'), borderColor=colors.HexColor('#CBD5E1'), borderWidth=.5, borderPadding=8, leading=14, spaceAfter=10, fontName='Courier', fontSize=8.5))
prompts = [
('1. Fixar a referencia oficial', 'Configure uma referencia oficial do dbt OSS, fixando versao, commit, executavel ou imagem, adapter, banco e SHA-256. Gere docs/REFERENCE_ENVIRONMENT.md com comandos reproduziveis. Nao use ../dbt-main como runtime. Criterio: smoke test deterministico e identidade verificavel.'),
('2. Criar o harness diferencial', 'Implemente um harness que execute a mesma fixture no dbt e no DataBuildra em diretorios isolados. Capture exit code, logs, SQL, schema, linhas, DAG e artefatos. Gere resultado pass/fail/not-tested. Criterio: diferencas reais nao podem ser aceitas silenciosamente.'),
('3. Definir normalizacao segura', 'Compare SQL, schemas, multiset de linhas, DAG e timestamps. Normalize somente whitespace, qualificadores temporarios, ordem irrelevante e UTC. Criterio: divergencia real de tipo, linha ou dependencia falha.'),
('4. Diferencial de parse e compile', 'Crie fixtures para ref, source, vars, macros, filtros, aliases, configuracao e erros. Compare SQL normalizado, DAG e diagnosticos. Criterio: publicar matriz por recurso sem declarar equivalencia nao executada.'),
('5. Diferencial de materializacao', 'Teste table, view, ephemeral, full-refresh, append, merge/upsert e delete+insert em duas ou mais cargas. Compare schema, multiset final, chaves e rollback. Criterio: perda de linhas ou tipos divergentes falha.'),
('6. Seeds, snapshots e freshness', 'Compare seed, snapshot check/timestamp e source freshness, incluindo primeira carga, repeticao, alteracao, tombstone, SLA, nulo e erro. Normalize timestamps para UTC. Compare historico, status e artefatos.'),
('7. Qualidade, hooks e falhas', 'Compare not_null, unique, accepted_values, testes singulares, armazenamento de falhas, hooks, cancelamento e reexecucao. Inclua falha e reparo. Criterio: status e linhas de falha coincidem ou a diferenca e classificada.'),
('8. Repetir por adapter', 'Execute a matriz em DuckDB, PostgreSQL e SQL Server com ambientes descartaveis. Separe evidencia native de differential. Cada celula deve registrar versao, fixture, banco, resultado, log e limitacao.'),
('9. Integrar ao CI', 'Crie jobs separados para unitario, diferencial DuckDB, PostgreSQL e SQL Server. Dependencia ausente deve ser blocked/not-tested no job especifico, nunca falso sucesso. Publique artefatos de comparacao.'),
('10. Gate de paridade e release', 'Gere docs/compatibility.md e relatorio com matriz, cobertura, divergencias aceitas e bloqueios. GO tecnico exige todas as celulas obrigatorias aprovadas; release publico exige tambem seguranca, instalacao limpa e aprovacao de publicacao.'),
]
story = [Paragraph('Prompts para implementar e comprovar paridade dbt', styles['Center']), Paragraph('DataBuildra | demanda documental | branch docs/parity-prompts-pdf', styles['Normal']), Spacer(1, 12), Paragraph('<b>Objetivo</b>', styles['Heading2']), Paragraph('Executar uma trilha de compatibilidade verificavel entre o DataBuildra e uma versao oficial fixada do dbt. Cada prompt deve gerar implementacao, testes e evidencias.', styles['BodyText']), Spacer(1, 8), Paragraph('<b>Regras</b>', styles['Heading2']), Paragraph('Use fixtures deterministicas e bancos descartaveis. Compare resultados observaveis. Normalize somente diferencas justificadas. Marque not-tested quando nao houver execucao real. Para cada nova demanda, atualize a main, crie uma branch nova e integre por Pull Request.', styles['BodyText']), Spacer(1, 12)]
for title, body in prompts:
    story.extend([Paragraph(title, styles['Heading2']), Paragraph(body, styles['Prompt'])])
story.extend([PageBreak(), Paragraph('Ordem recomendada', styles['Heading1']), Paragraph('1. Referencia e harness; 2. normalizacao; 3. parse/compile; 4. materializacoes; 5. seeds/snapshots/freshness; 6. qualidade/hooks; 7. adapters; 8. CI; 9. gate final.', styles['BodyText']), Spacer(1, 12), Paragraph('Criterio de conclusao', styles['Heading2']), Paragraph('Paridade deve ser declarada por celula da matriz, nunca como promessa global. Uma celula supported exige mesma entrada, mesmo adapter, mesmo banco, mesmo comando e mesmo resultado observavel nos dois motores.', styles['BodyText'])])
def footer(canvas, doc):
    canvas.saveState(); canvas.setFont('Helvetica', 8); canvas.setFillColor(colors.HexColor('#64748B')); canvas.drawString(18*mm, 9*mm, 'DataBuildra - prompts de paridade'); canvas.drawRightString(A4[0]-18*mm, 9*mm, f'Pagina {doc.page}'); canvas.restoreState()
SimpleDocTemplate(str(pdf), pagesize=A4, rightMargin=18*mm, leftMargin=18*mm, topMargin=16*mm, bottomMargin=16*mm, title='Prompts de paridade').build(story, onFirstPage=footer, onLaterPages=footer)
print(pdf)
