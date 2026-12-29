# Phase 1: Foundation
Needs: Phase 0. Do tasks in order. Gate: two organizations cannot see or change each other's data; other developers can start.

## P1-T1 Organization context and data isolation
1. ICurrentContext (user, organization, permissions); IOrganizationOwned marker.
2. Global filters applied automatically to every marked entity; OrganizationId stamped on insert; changes to it rejected.
3. Composite keys or checks that block cross-organization references.
4. Background jobs must set an organization explicitly; missing context throws.
Tests: read, list, update, delete and link across organizations all fail; an architecture test fails if an entity is neither marked nor on a reviewed global list.

## P1-T2 Sign-in
1. ASP.NET Core Identity, short-lived access tokens, hashed rotating refresh tokens with reuse detection.
2. Forced password change, lockout, rate limits, expiring reset tokens with attempt limits, no account enumeration.
3. Disabling a user or changing a role or password revokes sessions.
4. First platform administrator created by a one-time command reading a secret; no default password.

## P1-T3 Roles and permissions
1. Permissions named module.resource.action, one source in code.
2. Roles per organization; fallback policy denies.
3. Users cannot grant permissions they lack or edit their own role; only platform staff manage platform roles.
Tests: every endpoint is enumerated and must declare a permission or be on a reviewed anonymous list.

## P1-T4 Platform services
Organization and user management, per-organization settings, audit log (no file bytes, secrets or query strings), ProblemDetails, structured logging, security headers, strict CORS, safe numbering service, outbox.

## P1-T5 Web shell
Login, forced password change, refresh handling, permission-based navigation, en/am translation, responsive layout, shared table, form and dialog components. One permission map shared by routes and menu.

## P1-T7 SaaS onboarding and subscriptions (do after P1-T4)
1. Platform staff create an organization and its first administrator by invitation.
2. Core manages plans, limits, subscription status and renewal date. Finance records manual platform payments (FIN-10). Agree how confirmation and correction reach Core before wiring payment status into access decisions.
3. A suspended organization is restricted but keeps its data. Limits are enforced on the server.
Ask for the plan and suspension rules before coding.

## P1-T6 Documents
1. Tables Documents, DocumentVersions, DocumentLinks; bytes in SQL Server behind IFileStore.
2. Upload, download, new version, verify or reject, expiry date, search, history (PROJECT.md DM-01 to DM-10).
3. A module registers who may see documents linked to its records.
Tests: fake extension, oversized file, path characters in names, other organization, other renter.
