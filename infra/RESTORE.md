# Restore de la base de datos

La BD vive en Neon (`red-math-56242856`). Hay dos fuentes de restauración:

- **PITR**: historial continuo de la rama (hoy 1 día de retención).
- **Snapshots**: respaldo automático diario a las 09:00 UTC con 30 días de retención.

## Verificación ya realizada (2026-12-15)

Se creó una rama temporal desde `main` a las `2026-12-15T17:00:00Z`, se consultó y se eliminó:

```bash
neonctl branches create --project-id red-math-56242856 --name restore-drill --parent "2026-12-15T17:00:00Z" --no-secrets
neonctl psql restore-drill --project-id red-math-56242856 -- -c "SELECT count(*) FROM users;"
neonctl branches delete restore-drill --project-id red-math-56242856
```

Resultado: 3 usuarios, 9 settings y 23 migraciones (última `AddSignatureOtp`), es decir, el estado exacto de esa hora.

## Restaurar a un punto en el tiempo

1. Elige el timestamp objetivo dentro de la retención de historial.
2. Crea una rama restaurada y verifica:
   ```bash
   neonctl branches create --project-id red-math-56242856 --name restore-AAAAAMMDD --parent "AAAA-MM-DDTHH:MM:SSZ" --no-secrets
   neonctl psql restore-AAAAAMMDD --project-id red-math-56242856 -- -c "SELECT count(*) FROM users;"
   ```
3. Si el contenido es correcto, en Render actualiza `ConnectionStrings__Default` con la cadena de esa rama (Neon Console → Connect) y redeploya. No se imprime ni se commitea la cadena.
4. Conserva la rama vieja unos días y elimínala después:
   `neonctl branches delete <rama-vieja> --project-id red-math-56242856`

## Restaurar desde un snapshot

```bash
neonctl snapshots list --project-id red-math-56242856
neonctl snapshots restore <snapshot-id> --project-id red-math-56242856
```

Esto crea una rama con el contenido del snapshot; se aplica el mismo procedimiento de verificación y cambio de cadena en Render.

## Alertas

- Render usa `/health` como health check. El endpoint ahora consulta la BD y responde `503` si no conecta, por lo que una caída de base marca el servicio como unhealthy y dispara las notificaciones configuradas en Render.
- Neon y Render no exponen reglas de alerta por CLI en las versiones instaladas; las notificaciones de cuenta se configuran en sus dashboards.
- Vercel sí tiene reglas de alerta por CLI (`vercel alerts rules`), pero cubren el frontend, no la base.
