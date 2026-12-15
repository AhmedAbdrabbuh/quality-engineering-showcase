-- Rollback for release 2, in case the release is pulled.
DROP INDEX IF EXISTS ix_invoices_tenant_status;
ALTER TABLE invoices DROP CONSTRAINT IF EXISTS ck_invoices_status;
ALTER TABLE invoices DROP COLUMN IF EXISTS due_date;
ALTER TABLE invoices DROP COLUMN IF EXISTS status;
