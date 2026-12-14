-- Alinhamento manual do banco LOCAL, conferido em 14/12/2026.
-- Nao executar em producao como parte de um deploy.
-- Nao importa dados nem modifica __EFMigrationsHistory.
-- Antes de executar: conferir backup, ausencia de NULL nos campos obrigatorios
-- e MAX(OCTET_LENGTH(justificativa)) <= 65535. Consultar DEPLOY.md.
-- DDL no MySQL faz commit implicito: nao contar com ROLLBACK deste script.
SET SESSION lock_wait_timeout = 10;
SET SESSION sql_mode = CONCAT_WS(',', @@SESSION.sql_mode, 'STRICT_ALL_TABLES');

ALTER TABLE item
    DROP INDEX ix_item_analise,
    MODIFY COLUMN analise VARCHAR(2000) NULL DEFAULT NULL,
    MODIFY COLUMN categoria VARCHAR(500) NULL DEFAULT NULL,
    MODIFY COLUMN justificativa TEXT NULL,
    MODIFY COLUMN pergunta VARCHAR(200) NOT NULL,
    ADD INDEX ix_item_analise (analise(191));

-- CREATE INDEX IF NOT EXISTS nao e suportado pelo MySQL 8.
SET @ci_categoria_sql = IF(
    EXISTS (SELECT 1 FROM information_schema.STATISTICS
        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'item'
          AND INDEX_NAME = 'ix_item_categoria'),
    'DO 0',
    'CREATE INDEX ix_item_categoria ON item (categoria)'
);
PREPARE ci_categoria_stmt FROM @ci_categoria_sql;
EXECUTE ci_categoria_stmt;
DEALLOCATE PREPARE ci_categoria_stmt;

ALTER TABLE checklist
    MODIFY COLUMN modalidade VARCHAR(20) NOT NULL,
    MODIFY COLUMN tipo VARCHAR(255) NOT NULL,
    MODIFY COLUMN competencia VARCHAR(200) NOT NULL,
    MODIFY COLUMN data_criacao DATETIME(6) NULL,
    MODIFY COLUMN ajustes_confirmados_em DATETIME(6) NULL;

ALTER TABLE crono_analise
    MODIFY COLUMN fase VARCHAR(100) NOT NULL,
    MODIFY COLUMN data_inicio DATETIME(6) NULL,
    MODIFY COLUMN data_fim DATETIME(6) NULL;

ALTER TABLE elemento
    MODIFY COLUMN tipo VARCHAR(255) NOT NULL,
    MODIFY COLUMN elemento VARCHAR(200) NOT NULL,
    MODIFY COLUMN data_elemento DATETIME(6) NULL;

ALTER TABLE processo MODIFY COLUMN objeto TEXT NOT NULL;
