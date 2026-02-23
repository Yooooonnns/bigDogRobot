from pathlib import Path
from typing import Any

from reportlab.lib import colors
from reportlab.lib.enums import TA_LEFT, TA_CENTER
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle, getSampleStyleSheet
from reportlab.lib.units import cm
from reportlab.lib.utils import ImageReader
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, Table, TableStyle, Image

OUTPUT_FILE = Path(__file__).resolve().parent / "BigDogRobot_Manager_POC_Specification.pdf"
USE_CASE_IMAGE = Path(__file__).resolve().parent / "useCase.png"
ARCHITECTURE_IMAGE = Path(__file__).resolve().parent / "architectureDiagram.png"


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
    caption = ParagraphStyle(
        "Caption",
        parent=styles["Normal"],
        fontSize=8.8,
        leading=12,
        textColor=colors.HexColor("#374151"),
        alignment=TA_CENTER,
        spaceBefore=4,
        spaceAfter=6,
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
            "This document describes the current BigDogRobot proof-of-concept baseline as implemented in the repository. "
            "It records delivered capabilities, development prerequisites for robot connectivity, and the work required to move from a controlled POC to pilot readiness.",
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
        "Provide an end-to-end POC for four machine stations (Omega, Zeta1, Zeta2, Linquan) and warehouse delivery.",
        "Support role-oriented operation with a dedicated operator flow and a read-only IE supervision flow.",
        "Ensure key workflow actions are traceable through persistent machine state and workflow events.",
        "Maintain repeatable shift execution with reset capability and live telemetry visibility.",
    ]:
        story.append(bullet(item, body))

    story.append(Paragraph("3.2 Non-Goals (Current POC Phase)", h2))
    for item in [
        "No full enterprise integration layer (SAP/MES) in this phase.",
        "No final production-grade security and IAM model in this phase.",
        "No long-term analytics data warehouse; current persistence is scoped to operational workflow history.",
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
        "SQLite persistence for workflow machines and workflow events, including current operator identity.",
        "Shared contracts for workflow state, events, telemetry, and map payloads.",
        "Mock mode available for controlled demonstration without physical robot dependency.",
    ]:
        story.append(bullet(item, body))

    story.append(Paragraph("5.3 Development Prerequisites (Robot and Network)", h2))
    for item in [
        "Robot-side developer mode must be enabled by authorized personnel before direct API connectivity tests.",
        "The robot developer credential (password) is required and must be requested from the robot owner or Reeman support; it is intentionally not stored in source code.",
        "For real-device mode (UseMockMode=false), the Gateway host and robot must be on reachable network segments (same LAN/VLAN or routed path with firewall allowance on the configured robot TCP port).",
        "In local development, the application can remain on localhost while the Gateway connects to the robot IP, provided network policy allows outbound connectivity from the local machine.",
        "A pre-flight check should confirm robot IP, port, heartbeat behavior, and packet round-trip stability before operational testing.",
    ]:
        story.append(bullet(item, body))

    story.append(Spacer(1, 10))
    story.append(Paragraph("6. Visual Diagrams", h1))

    def append_diagram(image_path: Path, caption_text: str) -> None:
        if not image_path.exists():
            story.append(Paragraph(f"Diagram file missing: {image_path.name}", body))
            return

        image_reader = ImageReader(str(image_path))
        original_width, original_height = image_reader.getSize()
        max_width = doc.width
        max_height = 9.8 * cm

        scale = min(max_width / original_width, max_height / original_height)
        scaled_width = original_width * scale
        scaled_height = original_height * scale

        diagram = Image(str(image_path), width=scaled_width, height=scaled_height)
        diagram.hAlign = "CENTER"
        story.append(diagram)
        story.append(Paragraph(caption_text, caption))
        story.append(Spacer(1, 4))

    append_diagram(USE_CASE_IMAGE, "Figure 1 - BigDogRobot Use Case Diagram")
    append_diagram(ARCHITECTURE_IMAGE, "Figure 2 - BigDogRobot Architecture Diagram")

    story.append(Spacer(1, 10))
    story.append(Paragraph("7. Current State - Done Now", h1))

    done_data = [
        ["Domain", "Implemented Elements", "Status"],
        ["Operator UI", "Operator dashboard (/operator), per-machine pages (/operator/machine-{id}), checklist gating, operator ID sync, call/advance, reset shift", "Done"],
        ["IE Supervision UI", "Supervision dashboard (/ and /ie-supervision), KPIs, status filter, machine drill-down (/ie-supervision/machine-{id}), timeline, map and telemetry", "Done"],
        ["Workflow Engine", "Checklist complete, robot call, queue-based next caller assignment, warehouse fallback, reset cycle", "Done"],
        ["Persistence", "SQLite-backed workflow machine state and workflow event history with operator identity", "Done"],
        ["Gateway APIs", "Workflow endpoints (including operator update), machine detail, events, robot health/telemetry/map endpoints", "Done"],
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
    story.append(Paragraph("8. What Needs to Be Done", h1))
    story.append(Paragraph("8.1 Priority Workstream", h2))
    for item in [
        "Stabilize and validate real robot connectivity profile (port, heartbeat, network policy).",
        "Formalize developer-mode onboarding (password governance, approval, and secure handling procedure).",
        "Complete error code mapping with operator-friendly remediation messages.",
        "Harden persistence lifecycle with formal migrations, backup/restore procedure, and retention policy.",
        "Add role-based access control and audit trail for critical actions.",
        "Prepare pilot package governance: release process, runbook, and operational ownership.",
    ]:
        story.append(bullet(item, body))

    story.append(Spacer(1, 8))
    story.append(Paragraph("8.2 Expected Deliverables", h2))
    deliverables_data = [
        ["Deliverable", "Description", "Priority"],
        ["D1 - Connectivity baseline", "Validated robot communication in target environment", "High"],
        ["D2 - Dev-mode readiness", "Controlled process for robot developer-mode password and activation workflow", "High"],
        ["D3 - Security baseline", "Role model and access restrictions for operator/IE/admin", "High"],
        ["D4 - Operational traceability", "Migration-backed persistence, exportable logs, and retention guidance", "Medium"],
        ["D5 - Pilot handover package", "Runbook, deployment notes, acceptance checklist", "Medium"],
    ]

    deliverables_table = build_wrapped_table(
        deliverables_data,
        total_width=doc.width,
        column_ratios=[0.26, 0.56, 0.18],
        header_bg=colors.HexColor("#111827"),
    )
    story.append(deliverables_table)

    story.append(Spacer(1, 10))
    story.append(Paragraph("9. Functional Scope Presented", h1))
    for item in [
        "Operator workflow from checklist validation to call, advance, and warehouse delivery.",
        "IE supervision with real-time status, operator visibility, and activity timeline.",
        "Per-machine operational control and machine-level traceability.",
        "Gateway health and live telemetry/map visibility.",
    ]:
        story.append(bullet(item, body))

    story.append(Spacer(1, 8))
    story.append(Paragraph("10. Acceptance Criteria (POC Presentation)", h1))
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
