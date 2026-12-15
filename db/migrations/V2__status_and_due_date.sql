-- Release 2: add status and due date. Existing invoices must keep their data and get sensible values.
ALTER TABLE invoices ADD COLUMN status TEXT NOT NULL DEFAULT 'Issued';
ALTER TABLE invoices ADD COLUMN due_date DATE;
UPDATE invoices SET due_date = (created_utc AT TIME ZONE 'UTC')::date + 30 WHERE due_date IS NULL;
ALTER TABLE invoices ALTER COLUMN due_date SET NOT NULL;
ALTER TABLE invoices ADD CONSTRAINT ck_invoices_status CHECK (status IN ('Draft', 'Issued', 'Paid', 'Void'));
CREATE INDEX ix_invoices_tenant_status ON invoices (tenant, status);
