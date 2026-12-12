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
});
