\getenv senha ERP_LEITURA_PASSWORD
CREATE ROLE erp_leitura LOGIN PASSWORD :'senha';
ALTER ROLE erp_leitura SET default_transaction_read_only = on;
GRANT SELECT ON ALL TABLES IN SCHEMA public TO erp_leitura;
