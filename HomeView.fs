namespace StudentGradesApp.Views

open System.Drawing
open System.Globalization
open System.Windows.Forms
open StudentGradesApp

module HomeView =

    let private content padding =
        let layout = Theme.stack padding
        layout.AutoSize <- false
        layout.Dock <- DockStyle.Fill
        layout

    let private fill (layout: TableLayoutPanel) (control: Control) =
        let row = layout.RowCount
        layout.RowCount <- row + 1
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100.0f)) |> ignore
        control.Dock <- DockStyle.Fill
        control.Margin <- Padding(0)
        layout.Controls.Add(control, 0, row)

    let private classStatistics students =
        let panel = Theme.stack 12
        panel.BackColor <- Color.White

        let columns count =
            let row = new TableLayoutPanel(AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = count)
            for _ in 1..count do
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100.0f / float32 count)) |> ignore
            row

        let gradeTile title ((student, exam): StudentRecord * ExamRecord) =
            let tile = Theme.stack 0
            Theme.section (sprintf "%s  %s" title (exam.Grade.ToString(CultureInfo.CurrentCulture))) |> Theme.addRow tile 3
            let details = Theme.label (sprintf "%s — %s (%s)" student.Name exam.QuizTitle exam.QuizDate)
            details.MaximumSize <- Size(360, 46)
            Theme.addRow tile 0 details
            tile

        match Domain.calculateClassStatistics students with
        | None ->
            Theme.section "Class Statistics" |> Theme.addRow panel 4
            Theme.label "No exam grades recorded yet." |> Theme.addRow panel 0
        | Some stats ->
            Theme.section (sprintf "Class Statistics (%d exams)" stats.ExamCount) |> Theme.addRow panel 5

            let rates = columns 3
            rates.Controls.Add(Theme.label (sprintf "Class average: %.1f / 100" stats.Average), 0, 0)
            rates.Controls.Add(Theme.label (sprintf "Pass rate: %.1f%%" stats.PassRate), 1, 0)
            rates.Controls.Add(Theme.label (sprintf "Fail rate: %.1f%%" stats.FailRate), 2, 0)
            Theme.addRow panel 7 rates

            let extremes = columns 2
            extremes.Controls.Add(gradeTile "Highest Grade" stats.HighestGrade, 0, 0)
            extremes.Controls.Add(gradeTile "Lowest Grade" stats.LowestGrade, 1, 0)
            Theme.addRow panel 0 extremes

        panel

    let private latestSubmissionTab (data: SchoolData) =
        let tab = new TabPage("Latest Submission", BackColor = Color.White)
        let panel = content 16
        let submission =
            data.SubmittedFile
            |> Option.bind (fun file ->
                data.Students
                |> List.tryFind (fun student -> student.Id = file.StudentId)
                |> Option.map (fun student -> student, file))

        match submission with
        | Some (student, file) ->
            Theme.section file.QuizTitle |> Theme.addRow panel 5
            Theme.label (sprintf "%s   |   Score %.1f" student.Name file.Score) |> Theme.addRow panel 5
            Theme.label (sprintf "%s (%s)" file.Attachment.FileName (MockSubmissionModal.formatSize file.Attachment.SizeBytes))
            |> Theme.addRow panel 12
            let preview = MockSubmissionModal.previewBox 120
            preview.Text <- MockSubmissionModal.displayContent file.Attachment.Content
            fill panel preview
        | None -> Theme.label "No submission has been graded yet." |> Theme.addRow panel 0

        tab.Controls.Add(panel)
        tab

    let private studentsTab owner (state: AppState) commit =
        let students = state.Data.Students
        let directory = StudentsTableView.view students
        let panel = content 16
        let tab = new TabPage("Students Directory", BackColor = Color.White)
        let buttons = Theme.actions ()
        let add = Theme.button "Add Student" true
        let edit = Theme.button "Edit Student" false
        let manageGrades = Theme.button "Manage Exam Grades" false
        let delete = Theme.button "Delete Student" false
        let enrollment = Theme.button "Enrollment Code" false
        let grade = Theme.button "Grade Mock Submission" false
        let error = Theme.errorText ()

        let selected () = StudentsTableView.selectedStudent directory students
        let updateActions () =
            let selection = selected ()
            edit.Enabled <- selection.IsSome
            manageGrades.Enabled <- selection.IsSome
            delete.Enabled <- selection.IsSome
            enrollment.Enabled <-
                selection
                |> Option.exists (fun student ->
                    state.Data.StudentAccounts |> List.forall (fun account -> account.StudentId <> student.Id))

        let onSelected (action: StudentRecord -> unit) =
            selected () |> Option.iter action

        directory.SelectionChanged.Add(fun _ -> updateActions ())
        directory.CellDoubleClick.Add(fun args ->
            if args.RowIndex >= 0 then
                onSelected (fun student -> StudentModals.show owner state commit (Some student)))
        add.Click.Add(fun _ -> StudentModals.show owner state commit None)
        edit.Click.Add(fun _ -> onSelected (fun student -> StudentModals.show owner state commit (Some student)))
        manageGrades.Click.Add(fun _ -> onSelected (ExamGradesView.show owner state commit))
        grade.Click.Add(fun _ -> MockSubmissionModal.show owner state commit)

        delete.Click.Add(fun _ ->
            onSelected (fun student ->
                let message = sprintf "Delete the record for %s and their exam history?" student.Name
                if MessageBox.Show(owner, message, "Delete Student", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) = DialogResult.Yes then
                    match State.deleteStudent student.Id state |> Result.bind commit with
                    | Ok () -> ()
                    | Error message -> error.Text <- message))

        enrollment.Click.Add(fun _ ->
            onSelected (fun student ->
                match State.issueEnrollmentCode student.Id state with
                | Ok ({ ActiveModal = EnrollmentCodeModal code } as next) ->
                    match commit { next with ActiveModal = NoModal } with
                    | Ok () -> StudentModals.showEnrollment owner code
                    | Error message -> error.Text <- message
                | Error message -> error.Text <- message
                | Ok _ -> error.Text <- "The enrollment code could not be generated."))

        buttons.WrapContents <- true
        for control in [ add; edit; manageGrades; delete; enrollment; grade ] do
            buttons.Controls.Add(control)

        Theme.section (sprintf "Students Directory (%d)" students.Length) |> Theme.addRow panel 8
        Theme.addRow panel 8 buttons
        Theme.addRow panel 5 error
        fill panel directory
        updateActions ()
        tab.Controls.Add(panel)
        tab

    let private reportsTab (title: string) (report: Control) =
        let tab = new TabPage(title, BackColor = Color.White)
        tab.Controls.Add(report)
        tab

    let view owner (state: AppState) (user: RegisteredUser) navigate commit =
        let layout = content 20
        layout.BackColor <- Theme.canvas
        let header = new TableLayoutPanel(AutoSize = true, ColumnCount = 2)
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100.0f)) |> ignore
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)) |> ignore
        let title = Theme.heading "Student Grades Management"
        let signOut = Theme.button "Sign Out" false
        signOut.Click.Add(fun _ -> navigate (State.logout state))
        header.Controls.Add(title, 0, 0)
        header.Controls.Add(signOut, 1, 0)
        Theme.addRow layout 12 header

        let student = State.findStudentForUser user state.Data.Students
        Theme.addRow layout 12 (ProfilePanel.view user student)

        if Domain.isAdmin user.Role then
            Theme.addRow layout 12 (classStatistics state.Data.Students)
            let tabs = new TabControl()
            tabs.TabPages.Add(studentsTab owner state commit)
            tabs.TabPages.Add(latestSubmissionTab state.Data)
            tabs.TabPages.Add(reportsTab "Reports" (ReportsView.view state.Data.Students None true))
            fill layout tabs
        else
            let results = content 16
            results.BackColor <- Color.White
            Theme.section "My Quiz & Exam Results" |> Theme.addRow results 10
            fill results (ExamsTableView.view student)
            let resultsTab = new TabPage("My Results", BackColor = Color.White)
            resultsTab.Controls.Add(results)

            // Students get a read-only class report: class-wide figures and their own progress only.
            let tabs = new TabControl()
            tabs.TabPages.Add(resultsTab)
            tabs.TabPages.Add(reportsTab "Class Report" (ReportsView.view state.Data.Students student false))
            fill layout tabs

        layout
