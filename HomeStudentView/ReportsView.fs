namespace StudentGradesApp.Views

open System.Drawing
open System.Windows.Forms
open StudentGradesApp

/// Read-only analytics page. Teachers see the full report; students see
/// class-wide figures plus their own progress, without other students' names.
module ReportsView =

    let private oneDecimal (value: float) = sprintf "%.1f" value

    let private letterRange letter =
        match letter with
        | "A" -> "90 – 100"
        | "B" -> "80 – 89"
        | "C" -> "70 – 79"
        | "D" -> "50 – 69"
        | _ -> "0 – 49"

    /// A read-only grid sized to show every row without its own scrollbar.
    let private reportGrid name headers (rows: string list list) =
        let table = Theme.grid name headers
        table.Dock <- DockStyle.None
        table.ScrollBars <- ScrollBars.None
        table.TabStop <- false
        table.AutoSizeRowsMode <- DataGridViewAutoSizeRowsMode.None
        table.ColumnHeadersHeightSizeMode <- DataGridViewColumnHeadersHeightSizeMode.DisableResizing

        let rowHeight = table.Font.Height + 14
        table.RowTemplate.Height <- rowHeight
        table.ColumnHeadersHeight <- rowHeight + 4

        for cells in rows do
            table.Rows.Add(cells |> List.map box |> List.toArray) |> ignore

        table.Height <- table.ColumnHeadersHeight + rowHeight * rows.Length + 2
        table.SelectionChanged.Add(fun _ -> table.ClearSelection())
        table

    /// A row of evenly spaced "label: value" figures.
    let private figures (items: (string * string) list) =
        let row = new TableLayoutPanel(AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = items.Length)

        for _ in items do
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100.0f / float32 items.Length)) |> ignore

        items
        |> List.iteri (fun column (name, value) ->
            let cell = Theme.stack 0
            Theme.label name |> Theme.addRow cell 2
            Theme.section value |> Theme.addRow cell 0
            row.Controls.Add(cell, column, 0))

        row

    let private scoreSummary (students: StudentRecord list) (body: TableLayoutPanel) =
        let scores = Domain.allScores students
        Theme.section "Score Summary" |> Theme.addRow body 8

        match Domain.calculateClassStatistics students, Domain.median scores, Domain.standardDeviation scores with
        | Some stats, Some median, Some deviation ->
            figures
                [ "Exams graded", string stats.ExamCount
                  "Class average", oneDecimal stats.Average
                  "Median", oneDecimal median
                  "Standard deviation", oneDecimal deviation
                  "Pass rate", oneDecimal stats.PassRate + "%"
                  "Fail rate", oneDecimal stats.FailRate + "%" ]
            |> Theme.addRow body 20
        | _ -> Theme.label "No exam grades recorded yet." |> Theme.addRow body 20

    let private distribution (students: StudentRecord list) (body: TableLayoutPanel) =
        let bands = Domain.gradeDistribution students
        let total = bands |> List.sumBy snd

        let share count =
            if total = 0 then "—" else oneDecimal (100.0 * float count / float total) + "%"

        Theme.section "Grade Distribution" |> Theme.addRow body 8
        reportGrid
            "Grade distribution"
            [ "Letter", 15.0f; "Score range", 30.0f; "Exams", 20.0f; "Share", 35.0f ]
            (bands |> List.map (fun (letter, count) -> [ letter; letterRange letter; string count; share count ]))
        |> Theme.addRow body 20

    let private examBreakdown (students: StudentRecord list) (body: TableLayoutPanel) =
        match Domain.examSummaries students with
        | [] -> ()
        | summaries ->
            Theme.section "Exam Breakdown (hardest first)" |> Theme.addRow body 8
            reportGrid
                "Exam breakdown"
                [ "Exam", 36.0f; "Attempts", 12.0f; "Average", 13.0f; "Pass rate", 13.0f; "Highest", 13.0f; "Lowest", 13.0f ]
                (summaries
                 |> List.map (fun exam ->
                     [ exam.Title
                       string exam.Attempts
                       oneDecimal exam.Mean
                       oneDecimal exam.PassPercent + "%"
                       oneDecimal exam.Highest
                       oneDecimal exam.Lowest ]))
            |> Theme.addRow body 20

    let private rankingRows (ranked: (StudentRecord * float) list) =
        ranked
        |> List.mapi (fun index (student, average) ->
            [ string (index + 1)
              student.Name
              oneDecimal average
              Domain.letterGrade average
              Domain.trendText (Domain.studentTrend student.Exams) ])

    let private rankings (students: StudentRecord list) (body: TableLayoutPanel) =
        let headers = [ "#", 8.0f; "Student", 40.0f; "Average", 16.0f; "Letter", 12.0f; "Trend", 24.0f ]

        match Domain.rankStudents students with
        | [] -> ()
        | _ ->
            Theme.section "Top 3 Students" |> Theme.addRow body 8
            reportGrid "Top students" headers (rankingRows (Domain.topStudents 3 students)) |> Theme.addRow body 20
            Theme.section "Bottom 3 Students (lowest first)" |> Theme.addRow body 8
            reportGrid "Bottom students" headers (rankingRows (Domain.bottomStudents 3 students)) |> Theme.addRow body 20

    let private myProgress (student: StudentRecord) (body: TableLayoutPanel) =
        Theme.section "My Progress" |> Theme.addRow body 8

        match student.Exams with
        | [] -> Theme.label "You have no graded exams yet." |> Theme.addRow body 20
        | exams ->
            let average = Domain.calculateAverage exams
            let change =
                match Domain.averageChange exams with
                | Some points -> sprintf "%+.1f points per exam" points
                | None -> "—"

            figures
                [ "My average", oneDecimal average
                  "My letter grade", Domain.letterGrade average
                  "Trend", Domain.trendText (Domain.studentTrend exams)
                  "Average change", change ]
            |> Theme.addRow body 20

    /// Builds the report. Pass the signed-in student's record to add "My Progress";
    /// set showStudentDetails for the teacher's per-exam and per-student sections.
    let view (students: StudentRecord list) (viewer: StudentRecord option) (showStudentDetails: bool) : Control =
        let page = new Panel(Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White)
        let body = Theme.stack 16
        body.BackColor <- Color.White

        viewer |> Option.iter (fun student -> myProgress student body)
        scoreSummary students body
        distribution students body

        if showStudentDetails then
            examBreakdown students body
            rankings students body

        page.Controls.Add(body)
        page
