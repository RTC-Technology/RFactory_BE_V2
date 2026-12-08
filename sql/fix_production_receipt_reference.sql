-- ============================================================
-- Data fix: Phiếu nhập kho thành phẩm trỏ sai tham chiếu (Guide #8)
-- Reference: ReferenceId của phiếu thành phẩm phải là production_order.Id
-- ============================================================
-- Bản FE cũ lập phiếu nhập kho thành phẩm (ReceiptType = 2) với
--     ReferenceType = 'InspectionExecution', ReferenceId = inspection_execution.Id
-- trong khi cổng "KTCL trước nhập kho" coi ReferenceId của phiếu thành phẩm là
-- production_order.Id (để đối chiếu Trạng thái KTCL và cộng số lượng đã nhập trước đó).
-- Script quy đổi các phiếu cũ về (ReferenceType = 'ProductionOrder', ReferenceId = production_order.Id).
-- Chạy lại nhiều lần không đổi thêm bản ghi nào.
-- ============================================================

-- 1. Xem trước các phiếu sẽ được quy đổi
SELECT gr.`Id`                    AS `GoodsReceiptId`,
       gr.`ReceiptNo`,
       gr.`ReferenceId`           AS `OldInspectionExecutionId`,
       ie.`ExecutionNo`,
       ie.`ProductionOrderId`     AS `NewReferenceId`
FROM `goods_receipt` gr
JOIN `inspection_execution` ie
     ON ie.`Id` = gr.`ReferenceId`
    AND ie.`IsDeleted` = 0
WHERE gr.`IsDeleted` = 0
  AND gr.`ReceiptType` = 2
  AND gr.`ReferenceType` = 'InspectionExecution'
  AND ie.`ProductionOrderId` IS NOT NULL;

-- 2. Quy đổi
UPDATE `goods_receipt` gr
JOIN `inspection_execution` ie
     ON ie.`Id` = gr.`ReferenceId`
    AND ie.`IsDeleted` = 0
SET gr.`ReferenceType` = 'ProductionOrder',
    gr.`ReferenceId`   = ie.`ProductionOrderId`,
    gr.`UpdatedBy`     = 'system',
    gr.`UpdatedDate`   = NOW()
WHERE gr.`IsDeleted` = 0
  AND gr.`ReceiptType` = 2
  AND gr.`ReferenceType` = 'InspectionExecution'
  AND ie.`ProductionOrderId` IS NOT NULL;

-- 3. Kiểm tra: không còn phiếu thành phẩm nào tham chiếu Phiếu kiểm tra
SELECT COUNT(*) AS `RemainingInspectionReferences`
FROM `goods_receipt`
WHERE `IsDeleted` = 0
  AND `ReceiptType` = 2
  AND `ReferenceType` = 'InspectionExecution';
