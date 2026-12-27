INSERT INTO clientes (nome, email, uf)
SELECT 'Cliente ' || g, 'cliente' || g || '@exemplo.com',
       (ARRAY['SP','RJ','MG','PR','SC'])[1 + g % 5]
FROM generate_series(1, 50) g;
INSERT INTO produtos (sku, nome, preco)
SELECT 'SKU-' || lpad(g::text, 3, '0'), 'Produto ' || g, 10 + g * 7.35
FROM generate_series(1, 30) g;
INSERT INTO estoque SELECT id, (id * 37) % 200, 20 FROM produtos;
INSERT INTO pedidos (cliente_id, data_pedido, status)
SELECT 1 + (g * 7) % 50, current_date - (g * 13) % 180,
       CASE g % 10 WHEN 0 THEN 'cancelado' WHEN 1 THEN 'aberto' ELSE 'faturado' END
FROM generate_series(1, 300) g;
INSERT INTO itens_pedido
SELECT p.id, pr.id, 1 + (p.id + n) % 5, pr.preco
FROM pedidos p CROSS JOIN generate_series(1, 3) n
JOIN produtos pr ON pr.id = 1 + (p.id * 5 + n * 7) % 30;
INSERT INTO faturas (pedido_id, valor, vencimento, pago_em)
SELECT p.id, sum(i.quantidade * i.preco_unitario), p.data_pedido + 30,
       CASE WHEN p.id % 4 <> 0 AND p.data_pedido + 25 <= current_date
            THEN p.data_pedido + 25 END
FROM pedidos p JOIN itens_pedido i ON i.pedido_id = p.id
WHERE p.status = 'faturado' GROUP BY p.id;
