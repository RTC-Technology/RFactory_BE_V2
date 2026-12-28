namespace RFactory.Shared.Constants;

/// <summary>
/// Every permission code the API enforces, as <c>&lt;entity&gt;.&lt;action&gt;</c>.
///
/// The four actions line up with the HTTP verbs a controller exposes — <c>view</c> for
/// GET, <c>add</c> for POST, <c>edit</c> for PUT, <c>delete</c> for DELETE — so gating an
/// endpoint is mechanical and nobody has to invent a code.
///
/// Splitting <c>view</c> out from the write actions is what makes gating reads workable:
/// the machine screen also loads lines and areas, so its operator needs
/// <c>line.view</c> and <c>area.view</c> without ever getting <c>line.edit</c>.
///
/// Nested classes so call sites read as <c>PermissionCodes.Factory.Add</c>. Mirrors
/// <c>PERMISSIONS</c> in the Angular client — the two gate the same features from either
/// end and have to agree.
/// </summary>
public static class PermissionCodes
{
    public const string View = "view";
    public const string Add = "add";
    public const string Edit = "edit";
    public const string Delete = "delete";

    public static class Factory
    {
        public const string View = "factory.view";
        public const string Add = "factory.add";
        public const string Edit = "factory.edit";
        public const string Delete = "factory.delete";
    }

    public static class Area
    {
        public const string View = "area.view";
        public const string Add = "area.add";
        public const string Edit = "area.edit";
        public const string Delete = "area.delete";
    }

    public static class Line
    {
        public const string View = "line.view";
        public const string Add = "line.add";
        public const string Edit = "line.edit";
        public const string Delete = "line.delete";
    }

    public static class UnitCategory
    {
        public const string View = "unit-category.view";
        public const string Add = "unit-category.add";
        public const string Edit = "unit-category.edit";
        public const string Delete = "unit-category.delete";
    }

    public static class UnitConversion
    {
        public const string View = "unit-conversion.view";
        public const string Add = "unit-conversion.add";
        public const string Edit = "unit-conversion.edit";
        public const string Delete = "unit-conversion.delete";
    }

    public static class Unit
    {
        public const string View = "unit.view";
        public const string Add = "unit.add";
        public const string Edit = "unit.edit";
        public const string Delete = "unit.delete";
    }

    public static class ProductType
    {
        public const string View = "product-type.view";
        public const string Add = "product-type.add";
        public const string Edit = "product-type.edit";
        public const string Delete = "product-type.delete";
    }
    public static class ProductGroup
    {
        public const string View = "product-group.view";
        public const string Add = "product-group.add";
        public const string Edit = "product-group.edit";
        public const string Delete = "product-group.delete";
    }

    public static class Product
    {
        public const string View = "product.view";
        public const string Add = "product.add";
        public const string Edit = "product.edit";
        public const string Delete = "product.delete";
    }

    public static class Bom
    {
        public const string View = "bom.view";
        public const string Add = "bom.add";
        public const string Edit = "bom.edit";
        public const string Delete = "bom.delete";
    }

    public static class BomDetail
    {
        public const string View = "bom-detail.view";
        public const string Add = "bom-detail.add";
        public const string Edit = "bom-detail.edit";
        public const string Delete = "bom-detail.delete";
    }
    public static class BomProduct
    {
        public const string View = "bom-product.view";
        public const string Add = "bom-product.add";
        public const string Edit = "bom-product.edit";
        public const string Delete = "bom-product.delete";
    }

    public static class Routing
    {
        public const string View = "routing.view";
        public const string Add = "routing.add";
        public const string Edit = "routing.edit";
        public const string Delete = "routing.delete";
    }

    public static class RoutingOperation
    {
        public const string View = "routing-operation.view";
        public const string Add = "routing-operation.add";
        public const string Edit = "routing-operation.edit";
        public const string Delete = "routing-operation.delete";
    }
    public static class RoutingProduct
    {
        public const string View = "routing-product.view";
        public const string Add = "routing-product.add";
        public const string Edit = "routing-product.edit";
        public const string Delete = "routing-product.delete";
    }

    public static class Shift
    {
        public const string View = "shift.view";
        public const string Add = "shift.add";
        public const string Edit = "shift.edit";
        public const string Delete = "shift.delete";
    }

    public static class ShiftBreak
    {
        public const string View = "shift-break.view";
        public const string Add = "shift-break.add";
        public const string Edit = "shift-break.edit";
        public const string Delete = "shift-break.delete";
    }

    public static class MachineType
    {
        public const string View = "machine-type.view";
        public const string Add = "machine-type.add";
        public const string Edit = "machine-type.edit";
        public const string Delete = "machine-type.delete";
    }

    public static class Machine
    {
        public const string View = "machine.view";
        public const string Add = "machine.add";
        public const string Edit = "machine.edit";
        public const string Delete = "machine.delete";
    }

    public static class Organization
    {
        public const string View = "organization.view";
        public const string Add = "organization.add";
        public const string Edit = "organization.edit";
        public const string Delete = "organization.delete";
    }

    public static class User
    {
        public const string View = "user.view";
        public const string Add = "user.add";
        public const string Edit = "user.edit";
        public const string Delete = "user.delete";
    }

    public static class UserGroup
    {
        public const string View = "user-group.view";
        public const string Add = "user-group.add";
        public const string Edit = "user-group.edit";
        public const string Delete = "user-group.delete";
    }

    public static class FunctionGroup
    {
        public const string View = "function-group.view";
        public const string Add = "function-group.add";
        public const string Edit = "function-group.edit";
        public const string Delete = "function-group.delete";
    }

    public static class Function
    {
        public const string View = "function.view";
        public const string Add = "function.add";
        public const string Edit = "function.edit";
        public const string Delete = "function.delete";
    }

    public static class Menu
    {
        public const string View = "menu.view";
        public const string Add = "menu.add";
        public const string Edit = "menu.edit";
        public const string Delete = "menu.delete";
    }

    public static class Warehouse
    {
        public const string View = "warehouse.view";
        public const string Add = "warehouse.add";
        public const string Edit = "warehouse.edit";
        public const string Delete = "warehouse.delete";
    }

    public static class WarehouseZone
    {
        public const string View = "warehouse-zone.view";
        public const string Add = "warehouse-zone.add";
        public const string Edit = "warehouse-zone.edit";
        public const string Delete = "warehouse-zone.delete";
    }

    public static class WarehouseLocation
    {
        public const string View = "warehouse-location.view";
        public const string Add = "warehouse-location.add";
        public const string Edit = "warehouse-location.edit";
        public const string Delete = "warehouse-location.delete";
    }

    public static class GoodsReceipt
    {
        public const string View = "goods-receipt.view";
        public const string Add = "goods-receipt.add";
        public const string Edit = "goods-receipt.edit";
        public const string Delete = "goods-receipt.delete";
    }

    public static class GoodsReceiptDetail
    {
        public const string View = "goods-receipt-detail.view";
        public const string Add = "goods-receipt-detail.add";
        public const string Edit = "goods-receipt-detail.edit";
        public const string Delete = "goods-receipt-detail.delete";
    }

    public static class Supplier
    {
        public const string View = "supplier.view";
        public const string Add = "supplier.add";
        public const string Edit = "supplier.edit";
        public const string Delete = "supplier.delete";
    }

    public static class Employee
    {
        public const string View = "employee.view";
        public const string Add = "employee.add";
        public const string Edit = "employee.edit";
        public const string Delete = "employee.delete";
    }

    public static class GoodsIssue
    {
        public const string View = "goods-issue.view";
        public const string Add = "goods-issue.add";
        public const string Edit = "goods-issue.edit";
        public const string Delete = "goods-issue.delete";
    }

    public static class Settings
    {
        public const string View = "settings.view";
        public const string Edit = "settings.edit";
    }

    public static class Inventory
    {
        public const string View = "inventory.view";
        public const string Add = "inventory.add";
        public const string Edit = "inventory.edit";
        public const string Delete = "inventory.delete";
    }

    public static class InventoryTransaction
    {
        public const string View = "inventory-transaction.view";
        public const string Add = "inventory-transaction.add";
        public const string Edit = "inventory-transaction.edit";
        public const string Delete = "inventory-transaction.delete";
    }
    public static class InventoryReservations
    {
        public const string View = "inventory-reservations.view";
        public const string Add = "inventory-reservations.add";
        public const string Edit = "inventory-reservations.edit";
        public const string Delete = "inventory-reservations.delete";
    }
    public static class PurchaseOrder
    {
        public const string View = "purchase-order.view";
        public const string Add = "purchase-order.add";
        public const string Edit = "purchase-order.edit";
        public const string Delete = "purchase-order.delete";
    }
    public static class PurchaseOrderDetail
    {
        public const string View = "purchase-order-detail.view";
        public const string Add = "purchase-order-detail.add";
        public const string Edit = "purchase-order-detail.edit";
        public const string Delete = "purchase-order-detail.delete";
    }
    public static class PurchaseOrderDeliverySchedule
    {
        public const string View = "purchase-order-delivery-schedule.view";
        public const string Add = "purchase-order-delivery-schedule.add";
        public const string Edit = "purchase-order-delivery-schedule.edit";
        public const string Delete = "purchase-order-delivery-schedule.delete";
    }

    public static class PurchaseRequest
    {
        public const string View = "purchase-request.view";
        public const string Add = "purchase-request.add";
        public const string Edit = "purchase-request.edit";
        public const string Delete = "purchase-request.delete";
    }
    public static class PurchaseRequestDetail
    {
        public const string View = "purchase-request-detail.view";
        public const string Add = "purchase-request-detail.add";
        public const string Edit = "purchase-request-detail.edit";
        public const string Delete = "purchase-request-detail.delete";
    }

    public static class PickingPlan
    {
        public const string View = "picking-plan.view";
        public const string Add = "picking-plan.add";
        public const string Edit = "picking-plan.edit";
        public const string Delete = "picking-plan.delete";
    }
    public static class PickingPlanItem
    {
        public const string View = "picking-plan-item.view";
        public const string Add = "picking-plan-item.add";
        public const string Edit = "picking-plan-item.edit";
        public const string Delete = "picking-plan-item.delete";
    }
    public static class PickingPlanItemSource
    {
        public const string View = "picking-plan-item-source.view";
        public const string Add = "picking-plan-item-source.add";
        public const string Edit = "picking-plan-item-source.edit";
        public const string Delete = "picking-plan-item-source.delete";
    }
    public static class PickingPlanSource
    {
        public const string View = "picking-plan-source.view";
        public const string Add = "picking-plan-source.add";
        public const string Edit = "picking-plan-source.edit";
        public const string Delete = "picking-plan-source.delete";
    }
    public static class PickingTicket
    {
        public const string View = "picking-ticket.view";
        public const string Add = "picking-ticket.add";
        public const string Edit = "picking-ticket.edit";
        public const string Delete = "picking-ticket.delete";
    }
    public static class PickingTicketItem
    {
        public const string View = "picking-ticket-item.view";
        public const string Add = "picking-ticket-item.add";
        public const string Edit = "picking-ticket-item.edit";
        public const string Delete = "picking-ticket-item.delete";
    }
    public static class DeliveryNote
    {
        public const string View = "delivery-note.view";
        public const string Add = "delivery-note.add";
        public const string Edit = "delivery-note.edit";
        public const string Delete = "delivery-note.delete";
    }
    public static class DeliveryNoteItem
    {
        public const string View = "delivery-note-item.view";
        public const string Add = "delivery-note-item.add";
        public const string Edit = "delivery-note-item.edit";
        public const string Delete = "delivery-note-item.delete";
    }
    public static class DeliveryNoteSource
    {
        public const string View = "delivery-note-source.view";
        public const string Add = "delivery-note-source.add";
        public const string Edit = "delivery-note-source.edit";
        public const string Delete = "delivery-note-source.delete";
    }
    public static class DeliveryNoteSender
    {
        public const string View = "delivery-note-sender.view";
        public const string Add = "delivery-note-sender.add";
        public const string Edit = "delivery-note-sender.edit";
        public const string Delete = "delivery-note-sender.delete";
    }
    public static class DeliveryNoteReceiver
    {
        public const string View = "delivery-note-receiver.view";
        public const string Add = "delivery-note-receiver.add";
        public const string Edit = "delivery-note-receiver.edit";
        public const string Delete = "delivery-note-receiver.delete";
    }

    public static class PackingCheck
    {
        public const string View = "packing-check.view";
        public const string Add = "packing-check.add";
        public const string Edit = "packing-check.edit";
        public const string Delete = "packing-check.delete";
    }
    public static class PackingCheckItem
    {
        public const string View = "packing-check-item.view";
        public const string Add = "packing-check-item.add";
        public const string Edit = "packing-check-item.edit";
        public const string Delete = "packing-check-item.delete";
    }
    public static class PackingPackage
    {
        public const string View = "packing-package.view";
        public const string Add = "packing-package.add";
        public const string Edit = "packing-package.edit";
        public const string Delete = "packing-package.delete";
    }
    public static class PackingPackageItem
    {
        public const string View = "packing-package-item.view";
        public const string Add = "packing-package-item.add";
        public const string Edit = "packing-package-item.edit";
        public const string Delete = "packing-package-item.delete";
    }
    public static class PackingScanLog
    {
        public const string View = "packing-package-item.view";
        public const string Add = "packing-package-item.add";
        public const string Edit = "packing-package-item.edit";
        public const string Delete = "packing-package-item.delete";
    }
    public static class Company
    {
        public const string View = "company.view";
        public const string Add = "company.add";
        public const string Edit = "company.edit";
        public const string Delete = "company.delete";
    }
    public static class Workshop
    {
        public const string View = "workshop.view";
        public const string Add = "workshop.add";
        public const string Edit = "workshop.edit";
        public const string Delete = "workshop.delete";
    }
    public static class Department
    {
        public const string View = "department.view";
        public const string Add = "department.add";
        public const string Edit = "department.edit";
        public const string Delete = "department.delete";
    }
    public static class WorkCenter
    {
        public const string View = "workcenter.view";
        public const string Add = "workcenter.add";
        public const string Edit = "workcenter.edit";
        public const string Delete = "workcenter.delete";
    }
    public static class ProductionTeam
    {
        public const string View = "production-team.view";
        public const string Add = "production-team.add";
        public const string Edit = "production-team.edit";
        public const string Delete = "production-team.delete";
    }
    public static class ProductionTeamEmployee
    {
        public const string View = "production-team-employee.view";
        public const string Add = "production-team-employee.add";
        public const string Edit = "production-team-employee.edit";
        public const string Delete = "production-team-employee.delete";
    }
    public static class QualitySpecification
    {
        public const string View = "quality-specification.view";
        public const string Add = "quality-specification.add";
        public const string Edit = "quality-specification.edit";
        public const string Delete = "quality-specification.delete";
    }
    public static class QualitySpecificationItem
    {
        public const string View = "quality-specification-item.view";
        public const string Add = "quality-specification-item.add";
        public const string Edit = "quality-specification-item.edit";
        public const string Delete = "quality-specification-item.delete";
    }
    public static class QualitySpecificationProduct
    {
        public const string View = "quality-specification-product.view";
        public const string Add = "quality-specification-product.add";
        public const string Edit = "quality-specification-product.edit";
        public const string Delete = "quality-specification-product.delete";
    }
    public static class InspectionPlan
    {
        public const string View = "inspection-plan.view";
        public const string Add = "inspection-plan.add";
        public const string Edit = "inspection-plan.edit";
        public const string Delete = "inspection-plan.delete";
    }
    public static class InspectionItem
    {
        public const string View = "inspection-item.view";
        public const string Add = "inspection-item.add";
        public const string Edit = "inspection-item.edit";
        public const string Delete = "inspection-item.delete";
    }
    public static class InspectionExecution
    {
        public const string View = "inspection-execution.view";
        public const string Add = "inspection-execution.add";
        public const string Edit = "inspection-execution.edit";
        public const string Delete = "inspection-execution.delete";
    }
    public static class InspectionResult
    {
        public const string View = "inspection-result.view";
        public const string Add = "inspection-result.add";
        public const string Edit = "inspection-result.edit";
        public const string Delete = "inspection-result.delete";
    }
    public static class DefectGroup
    {
        public const string View = "defect-group.view";
        public const string Add = "defect-group.add";
        public const string Edit = "defect-group.edit";
        public const string Delete = "defect-group.delete";
    }
    public static class Defect
    {
        public const string View = "defect.view";
        public const string Add = "defect.add";
        public const string Edit = "defect.edit";
        public const string Delete = "defect.delete";
    }

    public static class SamplingPlan
    {
        public const string View = "sampling-plan.view";
        public const string Add = "sampling-plan.add";
        public const string Edit = "sampling-plan.edit";
        public const string Delete = "sampling-plan.delete";
    }
    public static class SamplingPlanRule
    {
        public const string View = "sampling-plan-rule.view";
        public const string Add = "sampling-plan-rule.add";
        public const string Edit = "sampling-plan-rule.edit";
        public const string Delete = "sampling-plan-rule.delete";
    }
    public static class Customer
    {
        public const string View = "customer.view";
        public const string Add = "customer.add";
        public const string Edit = "customer.edit";
        public const string Delete = "customer.delete";
    }
    public static class CustomerContact
    {
        public const string View = "customer-contact.view";
        public const string Add = "customer-contact.add";
        public const string Edit = "customer-contact.edit";
        public const string Delete = "customer-contact.delete";
    }
    public static class Lot
    {
        public const string View = "lot.view";
        public const string Add = "lot.add";
        public const string Edit = "lot.edit";
        public const string Delete = "lot.delete";
    }
    public static class LotRule
    {
        public const string View = "lot-rule.view";
        public const string Add = "lot-rule.add";
        public const string Edit = "lot-rule.edit";
        public const string Delete = "lot-rule.delete";
    }
    public static class LotRuleSequence
    {
        public const string View = "lot-rule-sequence.view";
        public const string Add = "lot-rule-sequence.add";
        public const string Edit = "lot-rule-sequence.edit";
        public const string Delete = "lot-rule-sequence.delete";
    }

    public static class ProductLotRule
    {
        public const string View = "product-lot-rule.view";
        public const string Add = "product-lot-rule.add";
        public const string Edit = "product-lot-rule.edit";
        public const string Delete = "product-lot-rule.delete";
    }
    public static class Serial
    {
        public const string View = "serial.view";
        public const string Add = "serial.add";
        public const string Edit = "serial.edit";
        public const string Delete = "serial.delete";
    }
    public static class SerialRule
    {
        public const string View = "serial-rule.view";
        public const string Add = "serial-rule.add";
        public const string Edit = "serial-rule.edit";
        public const string Delete = "serial-rule.delete";
    }
    public static class SerialRuleSequence
    {
        public const string View = "serial-rule-sequence.view";
        public const string Add = "serial-rule-sequence.add";
        public const string Edit = "serial-rule-sequence.edit";
        public const string Delete = "serial-rule-sequence.delete";
    }
    public static class TraceabilityRule
    {
        public const string View = "traceability-rule.view";
        public const string Add = "traceability-rule.add";
        public const string Edit = "traceability-rule.edit";
        public const string Delete = "traceability-rule.delete";
    }
    public static class TraceabilityRuleItem
    {
        public const string View = "traceability-rule-item.view";
        public const string Add = "traceability-rule-item.add";
        public const string Edit = "traceability-rule-item.edit";
        public const string Delete = "traceability-rule-item.delete";
    }
    public static class TraceabilityType
    {
        public const string View = "traceability-type.view";
        public const string Add = "traceability-type.add";
        public const string Edit = "traceability-type.edit";
        public const string Delete = "traceability-type.delete";
    }
    public static class MaintenanceType
    {
        public const string View = "maintenance-type.view";
        public const string Add = "maintenance-type.add";
        public const string Edit = "maintenance-type.edit";
        public const string Delete = "maintenance-type.delete";
    }
    public static class MaintenanceChecklist
    {
        public const string View = "maintenance-checklist.view";
        public const string Add = "maintenance-checklist.add";
        public const string Edit = "maintenance-checklist.edit";
        public const string Delete = "maintenance-checklist.delete";
    }
    public static class MaintenanceChecklistItem
    {
        public const string View = "maintenance-checklist-item.view";
        public const string Add = "maintenance-checklist-item.add";
        public const string Edit = "maintenance-checklist-item.edit";
        public const string Delete = "maintenance-checklist-item.delete";
    }
    public static class MaintenancePlan
    {
        public const string View = "maintenance-plan.view";
        public const string Add = "maintenance-plan.add";
        public const string Edit = "maintenance-plan.edit";
        public const string Delete = "maintenance-plan.delete";
    }
    public static class MaintenanceOrder
    {
        public const string View = "maintenance-order.view";
        public const string Add = "maintenance-order.add";
        public const string Edit = "maintenance-order.edit";
        public const string Delete = "maintenance-order.delete";
    }
    public static class MaintenanceOrderChecklist
    {
        public const string View = "maintenance-order-checklist.view";
        public const string Add = "maintenance-order-checklist.add";
        public const string Edit = "maintenance-order-checklist.edit";
        public const string Delete = "maintenance-order-checklist.delete";
    }
    public static class MaintenanceOrderChecklistItem
    {
        public const string View = "maintenance-order-checklist-item.view";
        public const string Add = "maintenance-order-checklist-item.add";
        public const string Edit = "maintenance-order-checklist-item.edit";
        public const string Delete = "maintenance-order-checklist-item.delete";
    }
    public static class FailureCode
    {
        public const string View = "failure-code.view";
        public const string Add = "failure-code.add";
        public const string Edit = "failure-code.edit";
        public const string Delete = "failure-code.delete";
    }
    public static class FailureGroup
    {
        public const string View = "failure-group.view";
        public const string Add = "failure-group.add";
        public const string Edit = "failure-group.edit";
        public const string Delete = "failure-group.delete";
    }
    public static class Country
    {
        public const string View = "country.view";
        public const string Add = "country.add";
        public const string Edit = "country.edit";
        public const string Delete = "country.delete";
    }
    public static class Province
    {
        public const string View = "province.view";
        public const string Add = "province.add";
        public const string Edit = "province.edit";
        public const string Delete = "province.delete";
    }
    public static class District
    {
        public const string View = "district.view";
        public const string Add = "district.add";
        public const string Edit = "district.edit";
        public const string Delete = "district.delete";
    }
    public static class Ward
    {
        public const string View = "ward.view";
        public const string Add = "ward.add";
        public const string Edit = "ward.edit";
        public const string Delete = "ward.delete";
    }
    public static class Currency
    {
        public const string View = "currency.view";
        public const string Add = "currency.add";
        public const string Edit = "currency.edit";
        public const string Delete = "currency.delete";
    }
    public static class SalesOrder
    {
        public const string View = "sales-order.view";
        public const string Add = "sales-order.add";
        public const string Edit = "sales-order.edit";
        public const string Delete = "sales-order.delete";
    }
    public static class SalesOrderItem
    {
        public const string View = "sales-order-item.view";
        public const string Add = "sales-order-item.add";
        public const string Edit = "sales-order-item.edit";
        public const string Delete = "sales-order-item.delete";
    }
    public static class SalesOrderPaymentSchedule
    {
        public const string View = "sales-order-payment-schedule.view";
        public const string Add = "sales-order-payment-schedule.add";
        public const string Edit = "sales-order-payment-schedule.edit";
        public const string Delete = "sales-order-payment-schedule.delete";
    }

    public static class Position
    {
        public const string View = "position.view";
        public const string Add = "position.add";
        public const string Edit = "position.edit";
        public const string Delete = "position.delete";
    }

    public static class Skill
    {
        public const string View = "skill.view";
        public const string Add = "skill.add";
        public const string Edit = "skill.edit";
        public const string Delete = "skill.delete";
    }

    public static class EmployeeSkill
    {
        public const string View = "employee-skill.view";
        public const string Add = "employee-skill.add";
        public const string Edit = "employee-skill.edit";
        public const string Delete = "employee-skill.delete";
    }

    public static class QrCode
    {
        public const string View = "qrcode.view";
        public const string Generate = "qrcode.generate";
        public const string Scan = "qrcode.scan";
    }

    public static class LabelTemplate
    {
        public const string View = "label-template.view";
        public const string Add = "label-template.add";
        public const string Edit = "label-template.edit";
        public const string Delete = "label-template.delete";
    }

    public static class PackingSpecification
    {
        public const string View = "packing-specification.view";
        public const string Add = "packing-specification.add";
        public const string Edit = "packing-specification.edit";
        public const string Delete = "packing-specification.delete";
    }

    public static class PackingNumberingRule
    {
        public const string View = "packing-numbering-rule.view";
        public const string Add = "packing-numbering-rule.add";
        public const string Edit = "packing-numbering-rule.edit";
        public const string Delete = "packing-numbering-rule.delete";
    }

    public static class MachineStatus
    {
        public const string View = "machine-status.view";
        public const string Add = "machine-status.add";
        public const string Edit = "machine-status.edit";
        public const string Delete = "machine-status.delete";
    }

    public static class ProductionOrder
    {
        public const string View = "production-order.view";
        public const string Add = "production-order.add";
        public const string Edit = "production-order.edit";
        public const string Delete = "production-order.delete";
        public const string Approve = "production-order.approve";
        public const string UpdateQcStatus = "production-order.update-qc-status";
    }

    public static class DetailedProductionPlan
    {
        public const string View = "detailed-production-plan.view";
        public const string Add = "detailed-production-plan.add";
        public const string Edit = "detailed-production-plan.edit";
        public const string Delete = "detailed-production-plan.delete";
        public const string Approve = "detailed-production-plan.approve";
    }
    public static class ProductionRequest
    {
        public const string View = "production-request.view";
        public const string Add = "production-request.add";
        public const string Edit = "production-request.edit";
        public const string Delete = "production-request.delete";
        public const string Approve = "production-request.approve";
    }
    public static class ProductionRequestItem
    {
        public const string View = "production-request-item.view";
        public const string Add = "production-request-item.add";
        public const string Edit = "production-request-item.edit";
        public const string Delete = "production-request-item.delete";
        public const string Approve = "production-request-item.approve";
    }

    public static class ProductionPlan
    {
        public const string View = "production-plan.view";
        public const string Add = "production-plan.add";
        public const string Edit = "production-plan.edit";
        public const string Delete = "production-plan.delete";
        public const string Approve = "production-plan.approve";
    }
    public static class ProductionPlanDetail
    {
        public const string View = "production-plan-detail.view";
        public const string Add = "production-plan-detail.add";
        public const string Edit = "production-plan-detail.edit";
        public const string Delete = "production-plan-detail.delete";
        public const string Approve = "production-plan-detail.approve";
    }
    public static class ProductionPlanDemand
    {
        public const string View = "production-plan-demand.view";
        public const string Add = "production-plan-demand.add";
        public const string Edit = "production-plan-demand.edit";
        public const string Delete = "production-plan-demand.delete";
        public const string Approve = "production-plan-demand.approve";
    }
    public static class ProductionPlanCalculation
    {
        public const string View = "production-plan-calculation.view";
        public const string Add = "production-plan-calculation.add";
        public const string Edit = "production-plan-calculation.edit";
        public const string Delete = "production-plan-calculation.delete";
        public const string Execute = "production-plan-calculation.execute";
    }
    public static class ProductionPlanFgBalance
    {
        public const string View = "production-plan-fg-balance.view";
        public const string Add = "production-plan-fg-balance.add";
        public const string Edit = "production-plan-fg-balance.edit";
        public const string Delete = "production-plan-fg-balance.delete";
        public const string Execute = "production-plan-fg-balance.execute";
    }
    public static class ProductionPlanMaterial
    {
        public const string View = "production-plan-material.view";
        public const string Add = "production-plan-material.add";
        public const string Edit = "production-plan-material.edit";
        public const string Delete = "production-plan-material.delete";
        public const string Execute = "production-plan-material.execute";
    }
    public static class ProductionPlanMaterialBalance
    {
        public const string View = "production-plan-material-balance.view";
        public const string Add = "production-plan-material-balance.add";
        public const string Edit = "production-plan-material-balance.edit";
        public const string Delete = "production-plan-material-balance.delete";
        public const string Execute = "production-plan-material-balance.execute";
    }
    public static class ProductionPlanMaterialSource
    {
        public const string View = "production-plan-material-source.view";
        public const string Add = "production-plan-material-source.add";
        public const string Edit = "production-plan-material-source.edit";
        public const string Delete = "production-plan-material-source.delete";
        public const string Execute = "production-plan-material-balance.execute";
    }
    public static class ProductionPlanMaterialReservation
    {
        public const string View = "production-plan-material-reservation.view";
        public const string Add = "production-plan-material-reservation.add";
        public const string Edit = "production-plan-material-reservation.edit";
        public const string Delete = "production-plan-material-reservation.delete";
        public const string Reserve = "production-plan-material-reservation.reserve";
    }
    public static class ProductionPlanMaterialReservationDetail
    {
        public const string View = "production-plan-material-reservation-detail.view";
        public const string Add = "production-plan-material-reservation-detail.add";
        public const string Edit = "production-plan-material-reservation-detail.edit";
        public const string Delete = "production-plan-material-reservation-detail.delete";
        public const string Reserve = "production-plan-material-reservation-detail.reserve";
    }

    #region Work Calendar
    public static class WorkCalendar
    {
        public const string View = "work-calendar.view";
        public const string Add = "work-calendar.add";
        public const string Edit = "work-calendar.edit";
        public const string Delete = "work-calendar.delete";
        public const string Reserve = "work-calendar.reserve";
    }
    public static class WorkCalendarShift
    {
        public const string View = "work-calendar-shift.view";
        public const string Add = "work-calendar-shift.add";
        public const string Edit = "work-calendar-shift.edit";
        public const string Delete = "work-calendar-shift.delete";
        public const string Reserve = "work-calendar-shift.reserve";
    }
    public static class WorkCalendarException
    {
        public const string View = "work-calendar-exception.view";
        public const string Add = "work-calendar-exception.add";
        public const string Edit = "work-calendar-exception.edit";
        public const string Delete = "work-calendar-exception.delete";
        public const string Reserve = "work-calendar-exception.reserve";
    }

    public static class WorkCalendarExceptionShift
    {
        public const string View = "work-calendar-exception-shift.view";
        public const string Add = "work-calendar-exception-shift.add";
        public const string Edit = "work-calendar-exception-shift.edit";
        public const string Delete = "work-calendar-exception-shift.delete";
        public const string Reserve = "work-calendar-exception-shift.reserve";
    }
    public static class WorkCalendarAssignment
    {
        public const string View = "work-calendar-assignment.view";
        public const string Add = "work-calendar-assignment.add";
        public const string Edit = "work-calendar-assignment.edit";
        public const string Delete = "work-calendar-assignment.delete";
        public const string Reserve = "work-calendar-assignment.reserve";
    }

    #endregion

    public static class InspectionRequest
    {
        public const string View = "inspection-request.view";
        public const string Add = "inspection-request.add";
        public const string Edit = "inspection-request.edit";
        public const string Delete = "inspection-request.delete";
    }

    public static class PackingBom
    {
        public const string View = "packing-bom.view";
        public const string Add = "packing-bom.add";
        public const string Edit = "packing-bom.edit";
        public const string Delete = "packing-bom.delete";
    }

    public static class PackingOrder
    {
        public const string View = "packing-order.view";
        public const string Add = "packing-order.add";
        public const string Edit = "packing-order.edit";
        public const string Delete = "packing-order.delete";
        public const string Approve = "packing-order.approve";
    }

    public static class PackingExecution
    {
        public const string View = "packing-execution.view";
        public const string Add = "packing-execution.add";
        public const string Edit = "packing-execution.edit";
        public const string Delete = "packing-execution.delete";
    }

    public static class DisassemblyBom
    {
        public const string View = "disassembly-bom.view";
        public const string Add = "disassembly-bom.add";
        public const string Edit = "disassembly-bom.edit";
        public const string Delete = "disassembly-bom.delete";
    }

    public static class DisassemblyOrder
    {
        public const string View = "disassembly-order.view";
        public const string Add = "disassembly-order.add";
        public const string Edit = "disassembly-order.edit";
        public const string Delete = "disassembly-order.delete";
        public const string Approve = "disassembly-order.approve";
    }

    public static class DisassemblyStatistic
    {
        public const string View = "disassembly-statistic.view";
        public const string Add = "disassembly-statistic.add";
        public const string Edit = "disassembly-statistic.edit";
        public const string Delete = "disassembly-statistic.delete";
    }

    public static class ProductionSchedule
    {
        public const string View = "production-schedule.view";
        public const string Add = "production-schedule.add";
        public const string Edit = "production-schedule.edit";
        public const string Delete = "production-schedule.delete";
    }

    public static class ProductionScheduleDetail
    {
        public const string View = "production-schedule-detail.view";
        public const string Add = "production-schedule-detail.add";
        public const string Edit = "production-schedule-detail.edit";
        public const string Delete = "production-schedule-detail.delete";
    }

    public static class ProductionTask
    {
        public const string View = "production-task.view";
        public const string Add = "production-task.add";
        public const string Edit = "production-task.edit";
        public const string Delete = "production-task.delete";
    }

    public static class ProductionTaskAssignment
    {
        public const string View = "production-task-assignment.view";
        public const string Add = "production-task-assignment.add";
        public const string Edit = "production-task-assignment.edit";
        public const string Delete = "production-task-assignment.delete";
    }

    public static class ProductionTaskExecution
    {
        public const string View = "production-task-execution.view";
        public const string Add = "production-task-execution.add";
        public const string Edit = "production-task-execution.edit";
        public const string Delete = "production-task-execution.delete";
    }

    public static class ProductionTaskResult
    {
        public const string View = "production-task-result.view";
        public const string Add = "production-task-result.add";
        public const string Edit = "production-task-result.edit";
        public const string Delete = "production-task-result.delete";
    }

    public static class UnitConversionPartner
    {
        public const string View = "unit-conversion-partner.view";
        public const string Add = "unit-conversion-partner.add";
        public const string Edit = "unit-conversion-partner.edit";
        public const string Delete = "unit-conversion-partner.delete";
    }
}
