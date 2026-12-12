import { Injectable } from '@angular/core';
import { HttpInterceptorFn } from '@angular/common/http';

type OidcSettings = { authority: string; clientId: string };
declare global { interface Window { __databuildraOidc?: OidcSettings; } }

@Injectable({ providedIn: 'root' })
export class BrowserOidc {
  private readonly tokenKey = 'databuildra.access-token';
  private readonly verifierKey = 'databuildra.pkce-verifier';
  private readonly settings = window.__databuildraOidc ?? (location.hostname === 'localhost' ? { authority: 'http://localhost:8180/realms/databuildra-dev', clientId: 'databuildra-api' } : undefined);
  get enabled() { return !!this.settings?.authority && !!this.settings.clientId; }
  get token() { return sessionStorage.getItem(this.tokenKey); }
  async initialize() {
    if (!this.enabled || !location.search.includes('code=')) return;
    const params = new URLSearchParams(location.search); const code = params.get('code'); const verifier = sessionStorage.getItem(this.verifierKey);
    if (!code || !verifier) return;
    const discovery = await fetch(`${this.settings!.authority}/.well-known/openid-configuration`).then(response => response.json());
    const form = new URLSearchParams({ grant_type: 'authorization_code', client_id: this.settings!.clientId, code, redirect_uri: location.origin + location.pathname, code_verifier: verifier });
    const result = await fetch(discovery.token_endpoint, { method: 'POST', headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body: form }).then(response => response.ok ? response.json() : Promise.reject(new Error('OIDC token exchange failed')));
    sessionStorage.setItem(this.tokenKey, result.access_token); sessionStorage.removeItem(this.verifierKey); history.replaceState({}, document.title, location.pathname);
  }
  async signIn() {
    if (!this.enabled) throw new Error('OIDC is not configured.');
    const verifier = crypto.randomUUID().replaceAll('-', '') + crypto.randomUUID().replaceAll('-', '');
    const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(verifier)); const challenge = btoa(String.fromCharCode(...new Uint8Array(digest))).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
    sessionStorage.setItem(this.verifierKey, verifier);
    const discovery = await fetch(`${this.settings!.authority}/.well-known/openid-configuration`).then(response => response.json());
    const params = new URLSearchParams({ client_id: this.settings!.clientId, response_type: 'code', scope: 'openid profile', redirect_uri: location.origin + location.pathname, code_challenge: challenge, code_challenge_method: 'S256' });
    location.assign(`${discovery.authorization_endpoint}?${params}`);
  }
  signOut() { sessionStorage.removeItem(this.tokenKey); }
}
export const bearerInterceptor: HttpInterceptorFn = (request, next) => {
  const token = sessionStorage.getItem('databuildra.access-token');
  return token ? next(request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })) : next(request);
};
