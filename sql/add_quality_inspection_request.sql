-- ============================================================
-- Migration: Add Quality Inspection Request (Yêu cầu kiểm tra chất lượng)
-- Reference: MISA AMIS Sản xuất - Yêu cầu kiểm tra chất lượng
-- ============================================================

-- 1. Bảng Yêu cầu kiểm tra chất lượng
CREATE TABLE IF NOT EXISTS `quality_inspection_request` (
    `Id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY COMMENT 'Primary Key',
    `CreatedDate` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT 'Thời điểm tạo',
    `CreatedBy` VARCHAR(50) NOT NULL COMMENT 'Người tạo',
    `UpdatedDate` DATETIME NULL COMMENT 'Thời điểm cập nhật',
    `UpdatedBy` VARCHAR(50) NULL COMMENT 'Người cập nhật',
    `IsDeleted` TINYINT(1) NOT NULL DEFAULT 0 COMMENT 'Đánh dấu đã xóa',

    `RequestNo` VARCHAR(50) NOT NULL COMMENT 'Số phiếu yêu cầu (VD: YCKT00001)',
    `RequestDate` DATE NOT NULL COMMENT 'Ngày yêu cầu',
    `Status` INT NOT NULL DEFAULT 1 COMMENT '1=Chưa thực hiện, 2=Đang thực hiện, 3=Đã hoàn thành, 4=Hủy bỏ',

    `InspectionPurpose` INT NOT NULL DEFAULT 1 COMMENT '1=Kiểm tra TP sau sản xuất, 2=Kiểm tra TP sau gia công',
    `InspectionObject` INT NOT NULL DEFAULT 1 COMMENT '1=Thành phẩm, 2=Công đoạn',

    `ProductionOrderId` BIGINT UNSIGNED NULL COMMENT 'ID lệnh sản xuất',
    `ProductionOrderNo` VARCHAR(50) NULL COMMENT 'Mã lệnh sản xuất',
    `ProductionOrderOperationId` BIGINT UNSIGNED NULL COMMENT 'ID công đoạn của lệnh sản xuất',
    `OperationName` VARCHAR(255) NULL COMMENT 'Tên công đoạn',
    `StatisticTicketNo` VARCHAR(50) NULL COMMENT 'Số phiếu thống kê (nếu kế thừa)',

    `OutsourcingOrderNo` VARCHAR(50) NULL COMMENT 'Số đơn thuê gia công',
    `OutsourcingSupplierName` VARCHAR(255) NULL COMMENT 'Đơn vị gia công',

    `ProductId` BIGINT UNSIGNED NULL COMMENT 'ID sản phẩm',
    `ProductCode` VARCHAR(50) NULL COMMENT 'Mã sản phẩm',
    `ProductName` VARCHAR(255) NULL COMMENT 'Tên sản phẩm',
    `ProductionDeadline` DATE NULL COMMENT 'Hạn sản xuất',
    `LotNo` VARCHAR(100) NULL COMMENT 'Số lô',
    `ExpiryDate` DATE NULL COMMENT 'Hạn sử dụng',

    `RequesterId` BIGINT UNSIGNED NULL COMMENT 'ID người yêu cầu',
    `RequesterName` VARCHAR(100) NULL COMMENT 'Tên người yêu cầu',
    `RequestingDepartmentId` BIGINT UNSIGNED NULL COMMENT 'ID đơn vị / bộ phận yêu cầu',
    `RequestingDepartmentName` VARCHAR(200) NULL COMMENT 'Tên đơn vị yêu cầu',
    `AssigneeId` BIGINT UNSIGNED NULL COMMENT 'ID người nhận yêu cầu',
    `AssigneeName` VARCHAR(100) NULL COMMENT 'Tên người nhận yêu cầu',
    `InspectionDueDate` DATE NOT NULL COMMENT 'Hạn kiểm tra',
    `Priority` INT NOT NULL DEFAULT 2 COMMENT '1=Thấp, 2=Vừa, 3=Cao',

    `RequestedQuantity` DECIMAL(18, 4) NOT NULL DEFAULT 0.0000 COMMENT 'Số lượng yêu cầu kiểm tra',
    `UnitId` BIGINT UNSIGNED NULL COMMENT 'ID đơn vị tính yêu cầu',
    `UnitName` VARCHAR(50) NULL COMMENT 'Đơn vị tính yêu cầu',
    `BaseUnitId` BIGINT UNSIGNED NULL COMMENT 'ID ĐVT chính',
    `BaseUnitName` VARCHAR(50) NULL COMMENT 'Tên ĐVT chính',
    `ConversionRate` DECIMAL(18, 6) NOT NULL DEFAULT 1.000000 COMMENT 'Tỷ lệ chuyển đổi',
    `ConversionFormula` VARCHAR(10) NULL COMMENT 'Phép tính (* hoặc /)',
    `ConvertedQuantity` DECIMAL(18, 4) NOT NULL DEFAULT 0.0000 COMMENT 'SL yêu cầu kiểm tra theo ĐVT chính',

    `AllowMultipleExecutions` TINYINT(1) NOT NULL DEFAULT 0 COMMENT 'YC kiểm tra nhiều lần (1=Cho phép lập nhiều phiếu KT)',
    `Description` TEXT NULL COMMENT 'Diễn giải yêu cầu kiểm tra chi tiết',
    `ReferencesJson` TEXT NULL COMMENT 'Danh sách chứng từ tham chiếu (JSON)',

    UNIQUE KEY `UX_qc_req_no` (`RequestNo`),
    KEY `IX_qc_req_date` (`RequestDate`),
    KEY `IX_qc_req_status` (`Status`),
    KEY `IX_qc_req_purpose` (`InspectionPurpose`),
    KEY `IX_qc_req_object` (`InspectionObject`),
    KEY `IX_qc_req_prod_order_id` (`ProductionOrderId`),
    KEY `IX_qc_req_product_id` (`ProductId`),
    KEY `IX_qc_req_dept_id` (`RequestingDepartmentId`),
    KEY `IX_qc_req_is_deleted` (`IsDeleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Yêu cầu kiểm tra chất lượng';

-- 2. Bổ sung liên kết Yêu cầu kiểm tra trên bảng Phiếu kiểm tra (inspection_execution)
SET @col_req := (
    SELECT COUNT(*) FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'inspection_execution' AND COLUMN_NAME = 'InspectionRequestId'
);
SET @sql_req := IF(@col_req = 0,
    'ALTER TABLE `inspection_execution` ADD COLUMN `InspectionRequestId` BIGINT UNSIGNED NULL COMMENT ''ID yêu cầu kiểm tra chất lượng'', ADD KEY `IX_insp_exec_request_id` (`InspectionRequestId`);',
    'SELECT 1;'
);
PREPARE stmt_req FROM @sql_req;
EXECUTE stmt_req;
DEALLOCATE PREPARE stmt_req;

SET @col_op := (
    SELECT COUNT(*) FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'inspection_execution' AND COLUMN_NAME = 'ProductionOrderOperationId'
);
SET @sql_op := IF(@col_op = 0,
    'ALTER TABLE `inspection_execution` ADD COLUMN `ProductionOrderOperationId` BIGINT UNSIGNED NULL COMMENT ''ID công đoạn sản xuất'';',
    'SELECT 1;'
);
PREPARE stmt_op FROM @sql_op;
EXECUTE stmt_op;
DEALLOCATE PREPARE stmt_op;
