# 0004 — Authentication: ASP.NET Core Identity + JWT with tenant claim

**Decision.**
- Users, password hashing, lockout and roles come from ASP.NET Core Identity (`AddIdentityCore`, Guid keys).
- Login (`POST /api/auth/login`) returns a signed JWT (HS256) with `sub`, `email`, `name`, `tenant_id` and `role` claims.
  Default lifetime 8 hours (one working shift). The signing key comes from configuration (`Jwt__SigningKey`), must be
  at least 32 bytes, and must be a secret outside Development.
- **Secure by default:** the authorization fallback policy requires an authenticated user *with* a `tenant_id` claim.
  Public endpoints opt out with `[AllowAnonymous]`. Tenant controllers also declare the policy explicitly.
- Roles: `Owner`, `Admin`, `Manager`, `Accountant`, `Operator` (tenant scoped) and `SuperAdmin` (platform, no tenant).
  Only an Owner can create another Owner.
- Portal admins all hold `SuperAdmin`. `users.is_master_admin` marks master admins, who manage the others;
  `users.platform_rights` (bit mask) limits what the rest may change. Both are read from the database on every change,
  not from the token. Changes to admin accounts run one at a time under an advisory lock and nobody can demote or
  remove themselves, so one active master admin always remains. Deleting an admin keeps the row (login, email and rights
  cleared) so history still names them. These changes are logged in `platform_audit_entries`, which belongs to no tenant.
- 5 failed attempts lock an account for 10 minutes. Login and sign-up are rate limited per IP.
- Self-service sign-up (`POST /api/auth/register`) creates a tenant on the Starter plan with a 30-day trial.

**Not yet done (tracked).** Refresh tokens and token revocation (needed before long-lived mobile sessions),
phone/OTP login (many operators use phone numbers rather than email), password reset email/SMS, 2FA for owners.
A suspended tenant is refused at login; tokens already issued stay valid until expiry, so suspension takes effect
within one token lifetime. Revocation will close that gap.
