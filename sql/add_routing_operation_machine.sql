-- ============================================================
-- Migration: Add MachineId (Device / Equipment) to routing_operation
-- Allows assigning a specific machine/device to each operation step
-- ============================================================

SET @col_machine := (
    SELECT COUNT(*) FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'routing_operation' AND COLUMN_NAME = 'MachineId'
);
SET @sql_machine := IF(@col_machine = 0,
    'ALTER TABLE `routing_operation` ADD COLUMN `MachineId` BIGINT UNSIGNED NULL COMMENT ''Thiết bị / Máy móc thực hiện công đoạn'';',
    'SELECT 1;'
);
PREPARE stmt_machine FROM @sql_machine;
EXECUTE stmt_machine;
DEALLOCATE PREPARE stmt_machine;

SET @idx_machine := (
    SELECT COUNT(*) FROM information_schema.STATISTICS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'routing_operation' AND INDEX_NAME = 'IX_routing_operation_machine_id'
);
SET @sql_idx := IF(@idx_machine = 0,
    'CREATE INDEX `IX_routing_operation_machine_id` ON `routing_operation` (`MachineId`);',
    'SELECT 1;'
);
PREPARE stmt_idx FROM @sql_idx;
EXECUTE stmt_idx;
DEALLOCATE PREPARE stmt_idx;
