-- ============================================================
-- Migration: Pre-Warehouse Quality Control Gate (Guide #8)
-- Reference: MISA AMIS Sản xuất - Kiểm tra chất lượng trước khi nhập kho thành phẩm
-- ============================================================

-- 1. System Setting table (cấu hình hệ thống, bao gồm QC trước nhập kho)
CREATE TABLE IF NOT EXISTS `system_setting` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY COMMENT 'Primary Key',
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT 'Thời điểm tạo',
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system' COMMENT 'Người tạo',
    `UpdatedDate` DATETIME NULL COMMENT 'Thời điểm cập nhật',
    `UpdatedBy` VARCHAR(50) NULL COMMENT 'Người cập nhật',
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0 COMMENT 'Đánh dấu đã xóa',

    `SettingKey` VARCHAR(100) NOT NULL COMMENT 'Khóa cấu hình',
    `SettingValue` TEXT NULL COMMENT 'Giá trị cấu hình',
    `Description` VARCHAR(500) NULL COMMENT 'Mô tả cấu hình',

    UNIQUE KEY `UX_system_setting_key` (`SettingKey`),
    KEY `IX_system_setting_is_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Thiết lập hệ thống';

-- Seed default QC pre-warehouse settings
INSERT IGNORE INTO `system_setting` (`CreatedBy`, `SettingKey`, `SettingValue`, `Description`)
VALUES
    ('system', 'QC.RequireBeforeWarehouseReceipt', 'false', 'Kiểm tra chất lượng thành phẩm trước khi nhập kho'),
    ('system', 'QC.ProductionStatusRule', 'AllApproved', 'Quy tắc cập nhật trạng thái KTCL của Lệnh sản xuất (AllApproved | AnyApproved | LatestExecution)'),
    ('system', 'QC.DeductInspectedQtyOnReceipt', 'false', 'Giảm trừ số lượng đã kiểm tra chất lượng khi lập phiếu nhập kho'),
    ('system', 'QC.AutoCreateReceipt', 'false', 'Tự động lập Phiếu nhập kho khi đạt kiểm tra chất lượng'),
    ('system', 'QC.AutoCreateReceiptBy', '["Passed"]', 'Điều kiện chất lượng tự động sinh phiếu nhập kho (Passed | Repairable | Downgraded)');

-- 2. Bổ sung trường duyệt nhập kho & SL kiểm tra trên Phiếu kiểm tra (inspection_execution)
SET @col_app := (
    SELECT COUNT(*) FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'inspection_execution' AND COLUMN_NAME = 'ApprovedForWarehouse'
);
SET @sql_app := IF(@col_app = 0,
    'ALTER TABLE `inspection_execution` ADD COLUMN `ApprovedForWarehouse` TINYINT(1) NULL COMMENT ''Đồng ý nhập kho (1=Có, 0=Không)'';',
    'SELECT 1;'
);
PREPARE stmt_app FROM @sql_app;
EXECUTE stmt_app;
DEALLOCATE PREPARE stmt_app;

SET @col_iqty := (
    SELECT COUNT(*) FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'inspection_execution' AND COLUMN_NAME = 'InspectedQuantity'
);
SET @sql_iqty := IF(@col_iqty = 0,
    'ALTER TABLE `inspection_execution` ADD COLUMN `InspectedQuantity` DECIMAL(18, 4) NULL COMMENT ''Số lượng đã kiểm tra chất lượng'';',
    'SELECT 1;'
);
PREPARE stmt_iqty FROM @sql_iqty;
EXECUTE stmt_iqty;
DEALLOCATE PREPARE stmt_iqty;

-- 3. Bổ sung Trạng thái KTCL trên Lệnh sản xuất (production_order)
SET @col_qcs := (
    SELECT COUNT(*) FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'production_order' AND COLUMN_NAME = 'QcStatus'
);
SET @sql_qcs := IF(@col_qcs = 0,
    'ALTER TABLE `production_order` ADD COLUMN `QcStatus` INT NULL COMMENT ''NULL/0=Chưa kiểm tra, 1=Đã kiểm tra - Đồng ý nhập kho, 2=Đã kiểm tra - Không đồng ý nhập kho'';',
    'SELECT 1;'
);
PREPARE stmt_qcs FROM @sql_qcs;
EXECUTE stmt_qcs;
DEALLOCATE PREPARE stmt_qcs;
