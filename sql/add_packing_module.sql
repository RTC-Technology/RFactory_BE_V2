-- ============================================================
-- Migration: Post-Production Packing Module (AMIS Đóng gói)
-- Reference: Định mức đóng gói, Lệnh đóng gói, Tiến độ đóng gói, Tem đóng gói
-- ============================================================

-- 1. Seed default Packing Settings & Barcode Config
INSERT IGNORE INTO `system_setting` (`CreatedBy`, `SettingKey`, `SettingValue`, `Description`)
VALUES
    ('system', 'Packing.EnableManagement', 'false', 'Cho phép quản lý lệnh đóng gói và theo dõi tiến độ đóng gói sản phẩm'),
    ('system', 'Packing.EnableMinMaxConversion', 'false', 'Cho phép quản lý tỷ lệ chuyển đổi tối thiểu và tối đa giữa ĐVT trước đóng gói và ĐVT đóng gói'),
    ('system', 'Packing.PrePackQtyVariancePolicy', 'WarnAndAllow', 'Chính sách cảnh báo khi SL SP trước đóng gói thực tế khác tỷ lệ chuyển đổi quy ước (NoWarn | WarnAndAllow | WarnAndBlock)'),
    ('system', 'Packing.BarcodeSeparator', '|', 'Ký tự ngăn cách các trường dữ liệu trong mã vạch / mã QR đóng gói'),
    ('system', 'Packing.BarcodeFields', '["PackageCode","ProductCode","LotNo","ActualPrePackQty"]', 'Thứ tự các trường cấu thành mã vạch / mã QR đóng gói');

-- 2. Extend label_template with PaperSizePreset & Margins (for visual label designer)
SET @col_psp := (SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'label_template' AND COLUMN_NAME = 'PaperSizePreset');
SET @sql_psp := IF(@col_psp = 0, 'ALTER TABLE `label_template` ADD COLUMN `PaperSizePreset` VARCHAR(50) NULL COMMENT ''Khổ giấy định sẵn (VD: 100x70mm)'';', 'SELECT 1;');
PREPARE s1 FROM @sql_psp; EXECUTE s1; DEALLOCATE PREPARE s1;

SET @col_mt := (SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'label_template' AND COLUMN_NAME = 'MarginTopMm');
SET @sql_mt := IF(@col_mt = 0, 'ALTER TABLE `label_template` ADD COLUMN `MarginTopMm` DECIMAL(8,2) NOT NULL DEFAULT 2.00, ADD COLUMN `MarginRightMm` DECIMAL(8,2) NOT NULL DEFAULT 2.00, ADD COLUMN `MarginBottomMm` DECIMAL(8,2) NOT NULL DEFAULT 2.00, ADD COLUMN `MarginLeftMm` DECIMAL(8,2) NOT NULL DEFAULT 2.00;', 'SELECT 1;');
PREPARE s2 FROM @sql_mt; EXECUTE s2; DEALLOCATE PREPARE s2;

-- 3. Packing BOM (Định mức đóng gói)
CREATE TABLE IF NOT EXISTS `packing_bom` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `BomCode` VARCHAR(50) NOT NULL,
    `BomName` VARCHAR(255) NOT NULL,
    `ProductId` BIGINT UNSIGNED NOT NULL,
    `ProductVariant` VARCHAR(150) NULL,
    `PrePackUnitId` BIGINT UNSIGNED NOT NULL,
    `PackUnitId` BIGINT UNSIGNED NOT NULL,
    `ConversionRate` DECIMAL(18,6) NOT NULL DEFAULT 1.000000,
    `MinConversionRate` DECIMAL(18,6) NULL,
    `MaxConversionRate` DECIMAL(18,6) NULL,
    `Version` VARCHAR(50) NULL,
    `EffectiveDate` DATE NULL,
    `LengthCm` DECIMAL(18,3) NOT NULL DEFAULT 0.000,
    `WidthCm` DECIMAL(18,3) NOT NULL DEFAULT 0.000,
    `HeightCm` DECIMAL(18,3) NOT NULL DEFAULT 0.000,
    `VolumeM3` DECIMAL(18,6) NOT NULL DEFAULT 0.000000,
    `WeightKg` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `IsDefault` TINYINT(1) NOT NULL DEFAULT 0,
    `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
    `Remark` TEXT NULL,

    UNIQUE KEY `UX_packing_bom_code` (`BomCode`),
    KEY `IX_packing_bom_product_id` (`ProductId`),
    KEY `IX_packing_bom_is_active` (`IsActive`),
    KEY `IX_packing_bom_is_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Định mức đóng gói (Packing BOM)';

CREATE TABLE IF NOT EXISTS `packing_bom_material` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `PackingBomId` BIGINT UNSIGNED NOT NULL,
    `MaterialProductId` BIGINT UNSIGNED NOT NULL,
    `UnitId` BIGINT UNSIGNED NULL,
    `QuantityPerPack` DECIMAL(18,6) NOT NULL DEFAULT 0.000000,
    `FixedWastage` DECIMAL(18,6) NOT NULL DEFAULT 0.000000,
    `WastageRatePercent` DECIMAL(10,4) NOT NULL DEFAULT 0.0000,
    `SortOrder` INT NOT NULL DEFAULT 1,
    `Remark` VARCHAR(255) NULL,

    KEY `IX_packing_bom_mat_bom_id` (`PackingBomId`),
    KEY `IX_packing_bom_mat_product_id` (`MaterialProductId`),
    KEY `IX_packing_bom_mat_is_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Vật tư đóng gói trên Định mức đóng gói';

-- 4. Packing Order (Lệnh đóng gói sau sản xuất)
CREATE TABLE IF NOT EXISTS `packing_order` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `OrderNo` VARCHAR(50) NOT NULL,
    `OrderDate` DATE NOT NULL,
    `SourceType` VARCHAR(30) NOT NULL DEFAULT 'PRODUCTION_ORDER',
    `ProductionOrderId` BIGINT UNSIGNED NULL,
    `ProductionOrderNo` VARCHAR(50) NULL,
    `FactoryId` BIGINT UNSIGNED NULL,
    `AssigneeEmployeeId` BIGINT UNSIGNED NULL,
    `DurationMinutes` INT NOT NULL DEFAULT 0,
    `DueDate` DATE NULL,
    `StartTime` DATETIME NULL,
    `EndTime` DATETIME NULL,
    `Priority` INT NOT NULL DEFAULT 2,
    `Status` INT NOT NULL DEFAULT 1,
    `ApprovalStatus` INT NOT NULL DEFAULT 1,
    `Description` TEXT NULL,
    `ReferencesJson` TEXT NULL,

    UNIQUE KEY `UX_packing_order_no` (`OrderNo`),
    KEY `IX_packing_order_date` (`OrderDate`),
    KEY `IX_packing_order_status` (`Status`),
    KEY `IX_packing_order_factory_id` (`FactoryId`),
    KEY `IX_packing_order_prod_order_id` (`ProductionOrderId`),
    KEY `IX_packing_order_is_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Lệnh đóng gói sau sản xuất';

CREATE TABLE IF NOT EXISTS `packing_order_pre_pack_item` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `PackingOrderId` BIGINT UNSIGNED NOT NULL,
    `SourceProductionOrderId` BIGINT UNSIGNED NULL,
    `SourceProductionOrderNo` VARCHAR(50) NULL,
    `ProductId` BIGINT UNSIGNED NOT NULL,
    `PrePackUnitId` BIGINT UNSIGNED NOT NULL,
    `LotNo` VARCHAR(100) NULL,
    `ManufactureDate` DATE NULL,
    `ExpiryDate` DATE NULL,
    `PrePackQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `PackingBomId` BIGINT UNSIGNED NULL,
    `PackUnitId` BIGINT UNSIGNED NULL,
    `ConversionRate` DECIMAL(18,6) NOT NULL DEFAULT 1.000000,
    `MinConversionRate` DECIMAL(18,6) NULL,
    `MaxConversionRate` DECIMAL(18,6) NULL,
    `PlannedPackQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `MinPackQty` DECIMAL(18,4) NULL,
    `MaxPackQty` DECIMAL(18,4) NULL,
    `SortOrder` INT NOT NULL DEFAULT 1,

    KEY `IX_po_prepack_order_id` (`PackingOrderId`),
    KEY `IX_po_prepack_is_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Sản phẩm trước đóng gói thuộc Lệnh đóng gói';

CREATE TABLE IF NOT EXISTS `packing_order_material` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `PackingOrderId` BIGINT UNSIGNED NOT NULL,
    `PrePackItemId` BIGINT UNSIGNED NULL,
    `SourceProductId` BIGINT UNSIGNED NULL,
    `LotNo` VARCHAR(100) NULL,
    `ManufactureDate` DATE NULL,
    `ExpiryDate` DATE NULL,
    `MaterialProductId` BIGINT UNSIGNED NOT NULL,
    `UnitId` BIGINT UNSIGNED NULL,
    `BomRatePerPack` DECIMAL(18,6) NOT NULL DEFAULT 0.000000,
    `FixedWastage` DECIMAL(18,6) NOT NULL DEFAULT 0.000000,
    `WastageRatePercent` DECIMAL(10,4) NOT NULL DEFAULT 0.0000,
    `StandardQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `WastageQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `RequiredQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `IssuedQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `SortOrder` INT NOT NULL DEFAULT 1,
    `Remark` VARCHAR(255) NULL,

    KEY `IX_po_mat_order_id` (`PackingOrderId`),
    KEY `IX_po_mat_is_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Vật tư đóng gói tổng hợp cho Lệnh đóng gói';

CREATE TABLE IF NOT EXISTS `packing_order_package` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `PackingOrderId` BIGINT UNSIGNED NOT NULL,
    `PrePackItemId` BIGINT UNSIGNED NOT NULL,
    `SequenceNo` INT NOT NULL DEFAULT 1,
    `PackageCode` VARCHAR(100) NOT NULL,
    `BarcodePayload` VARCHAR(500) NULL,
    `ProductId` BIGINT UNSIGNED NOT NULL,
    `PrePackUnitId` BIGINT UNSIGNED NULL,
    `PackUnitId` BIGINT UNSIGNED NULL,
    `LotNo` VARCHAR(100) NULL,
    `ManufactureDate` DATE NULL,
    `ExpiryDate` DATE NULL,
    `ExpectedPrePackQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `ActualPrePackQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `PackingStatus` INT NOT NULL DEFAULT 0,
    `QcStatus` INT NOT NULL DEFAULT 0,
    `IsPrinted` TINYINT(1) NOT NULL DEFAULT 0,
    `PrintedAt` DATETIME NULL,
    `PrintCount` INT NOT NULL DEFAULT 0,
    `PackedByEmployeeId` BIGINT UNSIGNED NULL,
    `PackedAt` DATETIME NULL,
    `DurationSeconds` INT NULL,
    `GoodsReceiptId` BIGINT UNSIGNED NULL,

    UNIQUE KEY `UX_po_pkg_code` (`PackageCode`),
    KEY `IX_po_pkg_order_id` (`PackingOrderId`),
    KEY `IX_po_pkg_prepack_id` (`PrePackItemId`),
    KEY `IX_po_pkg_is_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Danh sách sản phẩm đóng gói (Mã định danh đơn vị đóng gói)';

CREATE TABLE IF NOT EXISTS `packing_execution_log` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `PackingOrderId` BIGINT UNSIGNED NOT NULL,
    `PrePackItemId` BIGINT UNSIGNED NOT NULL,
    `PackageId` BIGINT UNSIGNED NOT NULL,
    `EmployeeId` BIGINT UNSIGNED NOT NULL,
    `RecordedAt` DATETIME NOT NULL,
    `DurationSeconds` INT NOT NULL DEFAULT 0,
    `ActualPrePackQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `QcResult` INT NOT NULL DEFAULT 1,
    `ScanPayload` VARCHAR(500) NULL,
    `Remark` VARCHAR(500) NULL,

    KEY `IX_po_exec_order_id` (`PackingOrderId`),
    KEY `IX_po_exec_employee_id` (`EmployeeId`),
    KEY `IX_po_exec_is_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Lịch sử ghi nhận kết quả đóng gói';

-- 5. Seed Sidebar Menu entries for Post-Production Packing (under group 5 "Đóng gói & Nhãn QR")
INSERT INTO `menu` (`Id`, `CreatedDate`, `CreatedBy`, `IsDeleted`, `Name`, `Url`, `Icon`, `Order`, `ParentId`, `FunctionId`)
VALUES
    (505, '2026-01-01 00:00:00', 'SYSTEM', 0, 'Định mức đóng gói', '/packing-boms',   'box',       5, 5, NULL),
    (506, '2026-01-01 00:00:00', 'SYSTEM', 0, 'Lệnh đóng gói',     '/packing-orders', 'workspace', 6, 5, NULL)
ON DUPLICATE KEY UPDATE
    `Name` = VALUES(`Name`),
    `Url` = VALUES(`Url`),
    `Icon` = VALUES(`Icon`),
    `Order` = VALUES(`Order`),
    `ParentId` = VALUES(`ParentId`),
    `IsDeleted` = 0;
