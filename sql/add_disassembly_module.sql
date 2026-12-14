-- ============================================================
-- Migration: Disassembly Module (AMIS Tháo dỡ)
-- Reference: Định mức tháo dỡ, Lệnh tháo dỡ, Tiến độ tháo dỡ, Phiếu thống kê tháo dỡ
-- ============================================================

-- 1. System Setting
INSERT IGNORE INTO `system_setting` (`CreatedBy`, `SettingKey`, `SettingValue`, `Description`)
VALUES ('system', 'Disassembly.EnableManagement', 'false', 'Cho phép quản lý Định mức tháo dỡ, Lệnh tháo dỡ và Thống kê tháo dỡ');

-- 2. Disassembly BOM (Định mức tháo dỡ)
CREATE TABLE IF NOT EXISTS `disassembly_bom` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `BomCode` VARCHAR(50) NOT NULL,
    `BomName` VARCHAR(255) NOT NULL,
    `SourceProductId` BIGINT UNSIGNED NOT NULL,
    `SourceUnitId` BIGINT UNSIGNED NOT NULL,
    `BomType` INT NOT NULL DEFAULT 1 COMMENT '1=Tỷ lệ cố định, 2=Số lượng cố định',
    `LossRatePercent` DECIMAL(10,4) NOT NULL DEFAULT 0.0000,
    `Version` VARCHAR(50) NULL,
    `EffectiveDate` DATE NULL,
    `RoutingId` BIGINT UNSIGNED NULL,
    `EstimatedDurationMinutes` INT NOT NULL DEFAULT 0,
    `IsDefault` TINYINT(1) NOT NULL DEFAULT 0,
    `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
    `Remark` TEXT NULL,

    UNIQUE KEY `UX_dis_bom_code` (`BomCode`),
    KEY `IX_dis_bom_source_prod` (`SourceProductId`),
    KEY `IX_dis_bom_active` (`IsActive`),
    KEY `IX_dis_bom_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Định mức tháo dỡ';

CREATE TABLE IF NOT EXISTS `disassembly_bom_output` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `DisassemblyBomId` BIGINT UNSIGNED NOT NULL,
    `RecoveredProductId` BIGINT UNSIGNED NOT NULL,
    `UnitId` BIGINT UNSIGNED NULL,
    `OutputNature` INT NOT NULL DEFAULT 1 COMMENT '1=Thành phẩm chính, 2=Phụ phẩm',
    `RecoveryRatePercent` DECIMAL(10,4) NOT NULL DEFAULT 0.0000,
    `FixedQuantity` DECIMAL(18,6) NOT NULL DEFAULT 0.000000,
    `SortOrder` INT NOT NULL DEFAULT 1,
    `Remark` VARCHAR(255) NULL,

    KEY `IX_dis_bom_out_bom_id` (`DisassemblyBomId`),
    KEY `IX_dis_bom_out_rec_prod` (`RecoveredProductId`),
    KEY `IX_dis_bom_out_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `disassembly_bom_operation` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `DisassemblyBomId` BIGINT UNSIGNED NOT NULL,
    `SequenceNo` INT NOT NULL DEFAULT 1,
    `OperationCode` VARCHAR(50) NOT NULL,
    `OperationName` VARCHAR(255) NOT NULL,
    `EstimatedMinutes` INT NOT NULL DEFAULT 0,
    `Description` VARCHAR(500) NULL,

    KEY `IX_dis_bom_op_bom_id` (`DisassemblyBomId`),
    KEY `IX_dis_bom_op_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 3. Disassembly Orders (Lệnh tháo dỡ)
CREATE TABLE IF NOT EXISTS `disassembly_order` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `OrderNo` VARCHAR(50) NOT NULL,
    `OrderDate` DATE NOT NULL,
    `SourceType` VARCHAR(30) NOT NULL DEFAULT 'MANUAL',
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

    UNIQUE KEY `UX_dis_order_no` (`OrderNo`),
    KEY `IX_dis_order_date` (`OrderDate`),
    KEY `IX_dis_order_status` (`Status`),
    KEY `IX_dis_order_factory` (`FactoryId`),
    KEY `IX_dis_order_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Lệnh tháo dỡ';

CREATE TABLE IF NOT EXISTS `disassembly_order_source_item` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `DisassemblyOrderId` BIGINT UNSIGNED NOT NULL,
    `SourceDocType` VARCHAR(30) NULL,
    `SourceDocId` BIGINT UNSIGNED NULL,
    `SourceDocNo` VARCHAR(50) NULL,
    `SourceProductId` BIGINT UNSIGNED NOT NULL,
    `UnitId` BIGINT UNSIGNED NOT NULL,
    `BaseUnitId` BIGINT UNSIGNED NULL,
    `ConversionRate` DECIMAL(18,6) NOT NULL DEFAULT 1.000000,
    `ConversionFormula` VARCHAR(10) NULL DEFAULT '*',
    `SourceQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `BaseSourceQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `DisassemblyBomId` BIGINT UNSIGNED NULL,
    `BomType` INT NOT NULL DEFAULT 1,
    `RoutingId` BIGINT UNSIGNED NULL,
    `IssueStatus` INT NOT NULL DEFAULT 0,
    `IssuedQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `DisassembledQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `PassedDisassembledQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `SortOrder` INT NOT NULL DEFAULT 1,

    KEY `IX_dis_ord_src_order_id` (`DisassemblyOrderId`),
    KEY `IX_dis_ord_src_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `disassembly_order_recovered_item` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `DisassemblyOrderId` BIGINT UNSIGNED NOT NULL,
    `SourceItemId` BIGINT UNSIGNED NOT NULL,
    `RecoveredProductId` BIGINT UNSIGNED NOT NULL,
    `UnitId` BIGINT UNSIGNED NULL,
    `OutputNature` INT NOT NULL DEFAULT 1,
    `RecoveryRateOrQty` DECIMAL(18,6) NOT NULL DEFAULT 0.000000,
    `PlannedQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `ActualRecoveredQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `QcPassedQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `ReceivedWarehouseQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `SortOrder` INT NOT NULL DEFAULT 1,

    KEY `IX_dis_ord_rec_order_id` (`DisassemblyOrderId`),
    KEY `IX_dis_ord_rec_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `disassembly_order_operation` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `DisassemblyOrderId` BIGINT UNSIGNED NOT NULL,
    `SourceItemId` BIGINT UNSIGNED NOT NULL,
    `RoutingOperationId` BIGINT UNSIGNED NULL,
    `OperationCode` VARCHAR(50) NOT NULL,
    `OperationName` VARCHAR(255) NOT NULL,
    `SequenceNo` INT NOT NULL DEFAULT 1,
    `Status` INT NOT NULL DEFAULT 1,

    KEY `IX_dis_ord_op_order_id` (`DisassemblyOrderId`),
    KEY `IX_dis_ord_op_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 4. Disassembly Statistics (Phiếu thống kê tháo dỡ)
CREATE TABLE IF NOT EXISTS `disassembly_statistic_ticket` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `TicketNo` VARCHAR(50) NOT NULL,
    `TicketDate` DATE NOT NULL,
    `DisassemblyOrderId` BIGINT UNSIGNED NOT NULL,
    `DisassemblyOrderNo` VARCHAR(50) NOT NULL,
    `TrackByOperator` TINYINT(1) NOT NULL DEFAULT 0,
    `TrackByMachine` TINYINT(1) NOT NULL DEFAULT 0,
    `ShiftId` BIGINT UNSIGNED NULL,
    `RecorderEmployeeId` BIGINT UNSIGNED NULL,
    `StartTime` DATETIME NOT NULL,
    `EndTime` DATETIME NOT NULL,
    `DowntimeMinutes` INT NOT NULL DEFAULT 0,
    `ActualDurationMinutes` INT NOT NULL DEFAULT 0,
    `DowntimeLogsJson` TEXT NULL,
    `Remark` TEXT NULL,

    UNIQUE KEY `UX_dis_stat_no` (`TicketNo`),
    KEY `IX_dis_stat_order_id` (`DisassemblyOrderId`),
    KEY `IX_dis_stat_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `disassembly_statistic_line` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `CreatedBy` VARCHAR(50) NOT NULL DEFAULT 'system',
    `UpdatedDate` DATETIME NULL,
    `UpdatedBy` VARCHAR(50) NULL,
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0,

    `TicketId` BIGINT UNSIGNED NOT NULL,
    `LineType` INT NOT NULL DEFAULT 1,
    `SourceItemId` BIGINT UNSIGNED NULL,
    `RecoveredItemId` BIGINT UNSIGNED NULL,
    `ProductId` BIGINT UNSIGNED NOT NULL,
    `UnitId` BIGINT UNSIGNED NULL,
    `Quantity` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `PassedQty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
    `MachineId` BIGINT UNSIGNED NULL,
    `EmployeeId` BIGINT UNSIGNED NULL,
    `StartTime` DATETIME NULL,
    `EndTime` DATETIME NULL,
    `DowntimeMinutes` INT NOT NULL DEFAULT 0,
    `Remark` VARCHAR(500) NULL,

    KEY `IX_dis_stat_line_ticket_id` (`TicketId`),
    KEY `IX_dis_stat_line_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 5. Sidebar Menus (under ParentId = 3 "Sản phẩm" and Execution group)
INSERT INTO `menu` (`Id`, `CreatedDate`, `CreatedBy`, `IsDeleted`, `Name`, `Url`, `Icon`, `Order`, `ParentId`, `FunctionId`)
VALUES
    (307, '2026-01-01 00:00:00', 'SYSTEM', 0, 'Định mức tháo dỡ',     '/disassembly-boms',       'box',       7, 3, NULL),
    (308, '2026-01-01 00:00:00', 'SYSTEM', 0, 'Lệnh tháo dỡ',         '/disassembly-orders',     'workspace', 8, 3, NULL),
    (309, '2026-01-01 00:00:00', 'SYSTEM', 0, 'Thống kê tháo dỡ',     '/disassembly-statistics', 'analytics', 9, 3, NULL)
ON DUPLICATE KEY UPDATE
    `Name` = VALUES(`Name`),
    `Url` = VALUES(`Url`),
    `Icon` = VALUES(`Icon`),
    `Order` = VALUES(`Order`),
    `ParentId` = VALUES(`ParentId`),
    `IsDeleted` = 0;
