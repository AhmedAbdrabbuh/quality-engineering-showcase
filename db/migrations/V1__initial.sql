-- Release 1: initial schema
CREATE TABLE invoices (
    id          SERIAL PRIMARY KEY,
    tenant      TEXT NOT NULL,
    customer    VARCHAR(100) NOT NULL,
    subtotal    NUMERIC(12,2) NOT NULL,
    gst         NUMERIC(12,2) NOT NULL,
    total       NUMERIC(12,2) NOT NULL,
    created_utc TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX ix_invoices_tenant ON invoices (tenant);
