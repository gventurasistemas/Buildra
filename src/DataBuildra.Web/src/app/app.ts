import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BrowserOidc } from './auth';

@Component({ selector: 'app-root', imports: [], templateUrl: './app.html', styleUrl: './app.scss' })
export class App {
  private readonly http = inject(HttpClient);
  protected readonly oidc = inject(BrowserOidc);
  protected readonly projects = signal<Project[]>([]); protected readonly connections = signal<Connection[]>([]); protected readonly runs = signal<Run[]>([]); protected readonly schedules = signal<Schedule[]>([]); protected readonly graph = signal<Graph | null>(null); protected readonly checks = signal<object[]>([]); protected readonly freshness = signal<object[]>([]); protected readonly selectedProject = signal<Project | null>(null); protected readonly error = signal(''); protected readonly loading = signal(false); protected readonly name = signal(''); protected readonly connectionName = signal(''); protected readonly secretReference = signal(''); protected readonly cronExpression = signal('0 8 * * *'); private selectionSequence = 0;
  constructor() { this.oidc.initialize().finally(() => { this.refresh(); this.refreshConnections(); }); }
  protected signIn() { this.oidc.signIn().catch(() => this.error.set('OIDC não está configurado ou não foi possível iniciar o login.')); }
  protected signOut() { this.oidc.signOut(); this.projects.set([]); this.runs.set([]); this.connections.set([]); }
  protected refresh() { this.loading.set(true); this.http.get<Project[]>('/api/v1/projects/').subscribe({ next: x => { this.projects.set(x); this.loading.set(false); }, error: () => { this.error.set('Não foi possível carregar projetos.'); this.loading.set(false); } }); }
  protected create() { const name = this.name().trim(); if (!name) return; this.http.post<Project>('/api/v1/projects/', { name }).subscribe({ next: () => { this.name.set(''); this.refresh(); }, error: () => this.error.set('Não foi possível criar o projeto.') }); }
  protected select(project: Project) { const sequence = ++this.selectionSequence; this.selectedProject.set(project); this.runs.set([]); this.schedules.set([]); this.graph.set(null); this.checks.set([]); this.freshness.set([]); const current = () => sequence === this.selectionSequence; this.http.get<Run[]>(`/api/v1/projects/${project.id}/runs`).subscribe({ next: x => { if (current()) this.runs.set(x); }, error: () => { if (current()) this.error.set('Não foi possível carregar runs.'); } }); this.http.get<Schedule[]>(`/api/v1/projects/${project.id}/schedules`).subscribe({ next: x => { if (current()) this.schedules.set(x); }, error: () => { if (current()) this.error.set('Não foi possível carregar agenda.'); } }); this.http.get<Graph>(`/api/v1/projects/${project.id}/graph`).subscribe({ next: x => { if (current()) this.graph.set(x); }, error: () => { if (current()) this.error.set('Não foi possível carregar o DAG.'); } }); this.http.get<object[]>(`/api/v1/projects/${project.id}/tests`).subscribe({ next: x => { if (current()) this.checks.set(x); }, error: () => { if (current()) this.error.set('Não foi possível carregar testes.'); } }); this.http.get<object[]>(`/api/v1/projects/${project.id}/freshness`).subscribe({ next: x => { if (current()) this.freshness.set(x); }, error: () => { if (current()) this.error.set('Não foi possível carregar freshness.'); } }); }
  protected refreshConnections() { this.http.get<Connection[]>('/api/v1/connections').subscribe({ next: x => this.connections.set(x), error: () => this.error.set('Não foi possível carregar conexões.') }); }
  protected createConnection() { const project = this.selectedProject(); const name = this.connectionName().trim(); const secretReference = this.secretReference().trim(); if (!project || !name || !secretReference) return; this.http.post<Connection>(`/api/v1/projects/${project.id}/connections`, { name, adapter: 'sqlserver', secretReference }).subscribe({ next: () => { this.connectionName.set(''); this.secretReference.set(''); this.refreshConnections(); }, error: () => this.error.set('Não foi possível criar a conexão. Use somente a referência do secret, não seu valor.') }); }
  protected createSchedule() { const project = this.selectedProject(); const cronExpression = this.cronExpression().trim(); if (!project || !cronExpression) return; this.http.post<Schedule>(`/api/v1/projects/${project.id}/schedules`, { cronExpression }).subscribe({ next: item => this.schedules.update(items => [...items, item]), error: () => this.error.set('Não foi possível criar a agenda. Informe cron de cinco campos.') }); }
  protected triggerSchedule(schedule: Schedule) { const project = this.selectedProject(); if (!project) return; this.http.post<Run>(`/api/v1/projects/${project.id}/schedules/${schedule.id}/run`, {}).subscribe({ next: run => this.runs.update(items => [run, ...items]), error: () => this.error.set('Não foi possível solicitar a execução da agenda.') }); }
  protected async importArtifacts(event: Event) {
    const project = this.selectedProject(); const files = (event.target as HTMLInputElement).files;
    if (!project || !files?.length) return;
    const payload: { manifestJson?: string; lineageJson?: string; freshnessJson?: string; runResultsJson?: string } = {};
    for (const file of Array.from(files)) {
      const json = await file.text();
      if (file.name === 'manifest.json') payload.manifestJson = json;
      else if (file.name === 'lineage.json') payload.lineageJson = json;
      else if (file.name === 'freshness.json') payload.freshnessJson = json;
      else if (file.name === 'run_results.json') payload.runResultsJson = json;
    }
    if (!Object.keys(payload).length) { this.error.set('Selecione manifest.json, lineage.json, freshness.json ou run_results.json.'); return; }
    this.http.post(`/api/v1/projects/${project.id}/artifacts`, payload).subscribe({ next: () => this.select(project), error: () => this.error.set('Não foi possível importar os artefatos publicados.') });
  }
  protected cancel(run: Run) { this.http.post<Run>(`/api/v1/runs/${run.id}/cancel`, {}).subscribe({ next: updated => this.runs.update(items => items.map(item => item.id === updated.id ? updated : item)), error: () => this.error.set('Não foi possível cancelar o run.') }); }
}
interface Project { id: string; name: string; createdAtUtc: string; }
interface Run { id: string; status: string; createdAtUtc: string; }
interface Connection { id: string; projectId: string; name: string; adapter: string; secretReference: string; }
interface Schedule { id: string; cronExpression: string; enabled: boolean; }
interface Graph { nodes: { id: string; name: string; type: string }[]; edges: object[]; }
