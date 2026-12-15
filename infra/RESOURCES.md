# Recursos de infraestructura

Registro sin secretos. Las credenciales viven en `.env.local` o en los paneles de cada servicio.

## Base de datos - Neon
- Organización: `org-red-bar-94101451`
- Proyecto: `gelyx-labs` (`red-math-56242856`), región `aws-us-east-1`, PostgreSQL 18
- Rama principal: `main` (`br-delicate-truth-bcqt6901`)
- Retención de historial (PITR): 1 día (plan actual)
- Snapshots automáticos: diario 09:00 UTC, retención 30 días (configurado 2026-12-15)
- CLI autenticado: `neonctl` (perfil DEFAULT, OAuth)

## API - Render
- Servicio: `gelyx-labs-api` (`srv-dbvqpd3m8hqs738n7o10`), Docker, rootDir `api`
- Health check: `/health` (valida conexión a la base)
- CLI autenticado: `render`

## Web - Vercel
- Proyecto: `gelyxs-labs` (URL pública usada por la app: `https://gelyxs-labs.vercel.app`)
- CLI autenticado: `vercel`

## Repositorio
- GitHub: `gerardo-alderete-desarrollos/gelyx-labs` (público)
- CLI autenticado: `gh`
