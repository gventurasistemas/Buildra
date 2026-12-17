import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { App } from './app';

describe('App', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [App, HttpClientTestingModule] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads projects and safe connection metadata from the API', async () => {
    const fixture = TestBed.createComponent(App); fixture.detectChanges(); await fixture.whenStable();
    http.expectOne('/api/v1/projects/').flush([{ id: 'p1', name: 'sales', createdAtUtc: '2026-12-11T00:00:00Z' }]);
    const connections = http.expectOne('/api/v1/connections');
    expect(connections.request.method).toBe('GET');
    connections.flush([{ id: 'c1', projectId: 'p1', name: 'warehouse', adapter: 'sqlserver', secretReference: 'DATABUILDRA_SQL_PASSWORD' }]);
  });

  it('ignores late responses from a project that is no longer selected', async () => {
    const fixture = TestBed.createComponent(App); fixture.detectChanges(); await fixture.whenStable();
    const projects = http.expectOne('/api/v1/projects/');
    http.expectOne('/api/v1/connections').flush([]);
    projects.flush([{ id: 'p1', name: 'one', createdAtUtc: '2026-12-11T00:00:00Z' }, { id: 'p2', name: 'two', createdAtUtc: '2026-12-12T00:00:00Z' }]);
    fixture.componentInstance['select']({ id: 'p1', name: 'one', createdAtUtc: '' });
    const oldRuns = http.expectOne('/api/v1/projects/p1/runs');
    http.expectOne('/api/v1/projects/p1/schedules');
    http.expectOne('/api/v1/projects/p1/graph');
    http.expectOne('/api/v1/projects/p1/tests');
    http.expectOne('/api/v1/projects/p1/freshness');
    fixture.componentInstance['select']({ id: 'p2', name: 'two', createdAtUtc: '' });
    http.match('/api/v1/projects/p2/runs')[0].flush([]);
    http.match('/api/v1/projects/p2/schedules')[0].flush([]);
    http.match('/api/v1/projects/p2/graph')[0].flush({ nodes: [], edges: [] });
    http.match('/api/v1/projects/p2/tests')[0].flush([]);
    http.match('/api/v1/projects/p2/freshness')[0].flush([]);
    oldRuns.flush([{ id: 'stale', status: 'succeeded', createdAtUtc: '' }]);
    expect(fixture.componentInstance['runs']()).toEqual([]);
  });
});
