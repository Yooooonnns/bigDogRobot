from pathlib import Path
from typing import Any

from reportlab.lib import colors
from reportlab.lib.enums import TA_LEFT, TA_CENTER
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle, getSampleStyleSheet
from reportlab.lib.units import cm
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, Table, TableStyle

OUTPUT_FILE = Path(__file__).resolve().parent / "BigDogRobot_Manager_POC_Specification.pdf"


def bullet(text: str, style: ParagraphStyle) -> Paragraph:
    return Paragraph(f"• {text}", style)


def build_wrapped_table(
    data: list[list[str]],
    total_width: float,
    column_ratios: list[float],
    header_bg: colors.Color,
) -> Table:
    ratio_sum = sum(column_ratios)
    col_widths = [(ratio / ratio_sum) * total_width for ratio in column_ratios]

    header_style = ParagraphStyle(
        "TableHeader",
        fontName="Helvetica-Bold",
        fontSize=8.3,
        leading=11,
        textColor=colors.white,
        alignment=TA_LEFT,
    )
    cell_style = ParagraphStyle(
        "TableCell",
        fontName="Helvetica",
        fontSize=8.3,
        leading=11,
        textColor=colors.HexColor("#111827"),
        alignment=TA_LEFT,
    )

    wrapped_rows: list[list[Paragraph]] = []
    for row_index, row in enumerate(data):
        style = header_style if row_index == 0 else cell_style
        wrapped_rows.append([Paragraph(str(cell), style) for cell in row])

    table = Table(wrapped_rows, colWidths=col_widths, repeatRows=1)
    table.setStyle(
        TableStyle(
            [
                ("BACKGROUND", (0, 0), (-1, 0), header_bg),
                ("GRID", (0, 0), (-1, -1), 0.3, colors.HexColor("#9CA3AF")),
                ("VALIGN", (0, 0), (-1, -1), "TOP"),
                ("LEFTPADDING", (0, 0), (-1, -1), 6),
                ("RIGHTPADDING", (0, 0), (-1, -1), 6),
                ("TOPPADDING", (0, 0), (-1, -1), 4),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 5),
                ("ROWBACKGROUNDS", (0, 1), (-1, -1), [colors.white, colors.HexColor("#F8FAFC")]),
            ]
        )
    )
    return table


def build_pdf() -> Path:
    styles = getSampleStyleSheet()

    title_style = ParagraphStyle(
        "TitleStyle",
        parent=styles["Title"],
        fontSize=20,
        leading=24,
        alignment=TA_CENTER,
        spaceAfter=12,
    )
    h1 = ParagraphStyle(
        "H1",
        parent=styles["Heading1"],
        fontSize=14,
        leading=18,
        textColor=colors.HexColor("#111827"),
        spaceBefore=8,
        spaceAfter=6,
    )
    h2 = ParagraphStyle(
        "H2",
        parent=styles["Heading2"],
        fontSize=11,
        leading=14,
        textColor=colors.HexColor("#1F2937"),
        spaceBefore=6,
        spaceAfter=4,
    )
    body = ParagraphStyle(
        "Body",
        parent=styles["Normal"],
        fontSize=9.5,
        leading=14,
        alignment=TA_LEFT,
    )

    doc = SimpleDocTemplate(
        str(OUTPUT_FILE),
        pagesize=A4,
        leftMargin=1.7 * cm,
        rightMargin=1.7 * cm,
        topMargin=1.6 * cm,
        bottomMargin=1.4 * cm,
        title="BigDogRobot - Manager POC Specification",
        author="BigDogRobot Team",
    )

    story: list[Any] = []

    story.append(Paragraph("BigDogRobot", title_style))
    story.append(Paragraph("BigDogRobot - Functional and Technical Specification", title_style))
    story.append(Spacer(1, 12))

    story.append(Paragraph("1. Summary", h1))
    story.append(
        Paragraph(
            "This specification defines the content and structure of the BigDogRobot POC package. "
            "It covers the current implemented scope, the target operational flow demonstrated in the app, and the remaining work required "
            "to move from validated POC to pilot-ready solution.",
            body,
        )
    )

    story.append(Paragraph("2. Motivation", h1))
    for item in [
        "Paper/manual workflow tracking does not ensure controlled execution and traceability for machine-to-warehouse logistics flow.",
        "Operational teams require a single interface to validate checklist conditions before robot-triggered workflow actions.",
        "Management needs visibility on readiness, status progression, and reproducible proof of process control.",
    ]:
        story.append(bullet(item, body))

    story.append(Paragraph("3. Goals and Non-Goals", h1))
    story.append(Paragraph("3.1 Goals", h2))
    for item in [
        "Provide an end-to-end POC for 4 machine packing points (M1-M4) and 1 warehouse delivery point.",
        "Enable role-oriented visibility: operator execution and IE supervision dashboards.",
        "Ensure every key workflow action is observable and auditable through timeline/events.",
        "Demonstrate repeatable cycle control with reset and real-time status updates.",
    ]:
        story.append(bullet(item, body))

    story.append(Paragraph("3.2 Non-Goals (Current POC Phase)", h2))
    for item in [
        "No full enterprise integration layer (SAP/MES) in this phase.",
        "No final production-grade security and IAM model in this phase.",
        "No full persistent operational historian for long-term reporting in this phase.",
    ]:
        story.append(bullet(item, body))

    story.append(Paragraph("4. Proposal and Method", h1))
    for item in [
        "Adopt 3-tier architecture: UI layer (Blazor) -> Gateway layer (.NET middleware) -> Robot communication layer (TCP / mock mode).",
        "Implement deterministic workflow states from checklist validation to packing call and warehouse delivery.",
        "Use supervision features (KPIs, filters, machine drill-down, timeline, map, telemetry) for operational control.",
        "Use a methodical readiness approach: functional coverage, run traceability, repeatability, and controlled reset.",
    ]:
        story.append(bullet(item, body))
    story.append(Spacer(1, 8))

    story.append(Paragraph("5. System Scope and Context", h1))
    story.append(Paragraph("5.1 Business Context", h2))
    for item in [
        "Operator team executes workflow actions on machine lines under checklist constraints.",
        "IE/management supervise execution health, progression, and event history in real-time.",
        "POC objective is operational validation of digital workflow orchestration and visibility.",
    ]:
        story.append(bullet(item, body))

    story.append(Paragraph("5.2 Technical Context", h2))
    for item in [
        "Blazor Server application for operator and IE dashboards.",
        "ASP.NET Core gateway with REST APIs and SignalR hub for telemetry/state propagation.",
        "Shared contracts for workflow state, events, telemetry, and map payloads.",
        "Mock mode available for controlled demonstration without physical robot dependency.",
    ]:
        story.append(bullet(item, body))

    story.append(Spacer(1, 10))
    story.append(Paragraph("6. Current State - Done Now", h1))

    done_data = [
        ["Domain", "Implemented Elements", "Status"],
        ["Operator UI", "Machine cards (M1-M4), checklist gating, call robot, send warehouse, reset shift", "Done"],
        ["IE Supervision UI", "KPIs, status filter, workflow table, timeline, map and telemetry", "Done"],
        ["Machine Drill-down", "Route /machines/{id} with machine-specific actions and activity", "Done"],
        ["Workflow Engine", "Checklist complete, robot call, warehouse delivery, reset cycle", "Done"],
        ["Gateway APIs", "Workflow, machine detail, events, robot health/telemetry/map endpoints", "Done"],
        ["Validation", "Build and tests passing in current branch", "Done"],
    ]

    done_table = build_wrapped_table(
        done_data,
        total_width=doc.width,
        column_ratios=[0.22, 0.60, 0.18],
        header_bg=colors.HexColor("#0F172A"),
    )
    story.append(done_table)

    story.append(Spacer(1, 10))
    story.append(Paragraph("7. What Needs to Be Done", h1))
    story.append(Paragraph("7.1 Priority Workstream", h2))
    for item in [
        "Stabilize and validate real robot connectivity profile (port, heartbeat, network policy).",
        "Complete error code mapping with operator-friendly remediation messages.",
        "Add persistent storage for workflow and event history for traceability beyond runtime memory.",
        "Add role-based access control and audit trail for critical actions.",
        "Prepare pilot package governance: release process, runbook, and operational ownership.",
    ]:
        story.append(bullet(item, body))

    story.append(Spacer(1, 8))
    story.append(Paragraph("7.2 Expected Deliverables", h2))
    deliverables_data = [
        ["Deliverable", "Description", "Priority"],
        ["D1 - Connectivity baseline", "Validated robot communication in target environment", "High"],
        ["D2 - Operational traceability", "Persistent event history and exportable logs", "High"],
        ["D3 - Security baseline", "Role model and access restrictions for operator/IE/admin", "High"],
        ["D4 - Pilot handover package", "Runbook, deployment notes, acceptance checklist", "Medium"],
    ]

    deliverables_table = build_wrapped_table(
        deliverables_data,
        total_width=doc.width,
        column_ratios=[0.26, 0.56, 0.18],
        header_bg=colors.HexColor("#111827"),
    )
    story.append(deliverables_table)

    story.append(Spacer(1, 10))
    story.append(Paragraph("8. Functional Scope Presented", h1))
    for item in [
        "Operator workflow from checklist to warehouse delivery.",
        "IE supervision with real-time status and activity visibility.",
        "Per-machine operational control and machine-level traceability.",
        "Gateway health and live telemetry/map visibility.",
    ]:
        story.append(bullet(item, body))

    story.append(Spacer(1, 8))
    story.append(Paragraph("9. Acceptance Criteria (POC Presentation)", h1))
    for item in [
        "All core workflow actions execute successfully from the UI without manual backend intervention.",
        "IE dashboard reflects workflow transitions and events within expected refresh/real-time behavior.",
        "Machine detail view provides consistent status and event history for selected machine.",
        "POC can be reset and rerun for repeatable demonstration.",
    ]:
        story.append(bullet(item, body))

    story.append(Spacer(1, 6))

    doc.build(story)
    return OUTPUT_FILE


if __name__ == "__main__":
    path = build_pdf()
    print(f"Generated: {path}")
