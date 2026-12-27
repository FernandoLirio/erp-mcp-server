CREATE TABLE clientes (
  id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  nome text NOT NULL, email text NOT NULL UNIQUE, uf char(2) NOT NULL);
CREATE TABLE produtos (
  id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  sku text NOT NULL UNIQUE, nome text NOT NULL,
  preco numeric(12,2) NOT NULL CHECK (preco > 0));
CREATE TABLE estoque (
  produto_id int PRIMARY KEY REFERENCES produtos,
  quantidade int NOT NULL CHECK (quantidade >= 0), minimo int NOT NULL);
CREATE TABLE pedidos (
  id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  cliente_id int NOT NULL REFERENCES clientes, data_pedido date NOT NULL,
  status text NOT NULL CHECK (status IN ('aberto','faturado','cancelado')));
CREATE TABLE itens_pedido (
  pedido_id int REFERENCES pedidos, produto_id int REFERENCES produtos,
  quantidade int NOT NULL CHECK (quantidade > 0),
  preco_unitario numeric(12,2) NOT NULL,
  PRIMARY KEY (pedido_id, produto_id));
CREATE TABLE faturas (
  id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  pedido_id int NOT NULL UNIQUE REFERENCES pedidos,
  valor numeric(12,2) NOT NULL, vencimento date NOT NULL, pago_em date);
CREATE INDEX ON pedidos (data_pedido);
CREATE INDEX ON faturas (vencimento) WHERE pago_em IS NULL;
