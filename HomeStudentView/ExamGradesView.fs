namespace StudentGradesApp.Views

open System
open System.Drawing
open System.Globalization
open System.Windows.Forms
open StudentGradesApp

module ExamGradesView =

    let private showEditor owner (existing: ExamRecord option) save =
        let title = if existing.IsSome then "Edit Exam Score" else "Add Exam"
        let window, body = Theme.dialog title 420
        use window = window
        let examTitle = Theme.input "Exam title"
        let date = new DateTimePicker(AccessibleName = "Exam date", Format = DateTimePickerFormat.Short)
        let score = Theme.input "Score"
        let error = Theme.errorText ()
        let submit = Theme.button "Save" true
        let cancel = Theme.button "Cancel" false
        let buttons = Theme.actions ()

        match existing with
        | Some exam ->
            let label = Theme.label (sprintf "%s   |   %s" exam.QuizTitle exam.QuizDate)
            label.MaximumSize <- Size(376, 0)
            Theme.addRow body 12 label
            score.Text <- exam.Grade.ToString(CultureInfo.CurrentCulture)
        | None ->
            Theme.label "Exam title" |> Theme.addRow body 4
            Theme.addRow body 10 examTitle
            Theme.label "Exam date" |> Theme.addRow body 4
            Theme.addRow body 10 date

        submit.Click.Add(fun _ ->
            match Double.TryParse(score.Text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture) with
            | true, value ->
                match save examTitle.Text (DateOnly.FromDateTime date.Value) value with
                | Ok () -> window.DialogResult <- DialogResult.OK
                | Error message -> error.Text <- message
            | false, _ -> error.Text <- "Enter a numeric score between 0 and 100.")

        cancel.DialogResult <- DialogResult.Cancel
        window.AcceptButton <- submit
        window.CancelButton <- cancel
        buttons.Controls.Add(submit)
        buttons.Controls.Add(cancel)

        Theme.label "Score (0–100)" |> Theme.addRow body 4
        Theme.addRow body 8 score
        Theme.addRow body 8 error
        Theme.addRow body 0 buttons
        window.ShowDialog(owner) |> ignore

    let show owner (initialState: AppState) commit (student: StudentRecord) =
        let window, body = Theme.dialog "Manage Exam Grades" 650
        use window = window
        let table = ExamsTableView.createGrid "Student exams"
        table.MinimumSize <- Size(0, 240)
        let add = Theme.button "Add Exam" true
        let edit = Theme.button "Edit Score" false
        let delete = Theme.button "Delete Exam" false
        let close = Theme.button "Done" false
        let buttons = Theme.actions ()
        let error = Theme.errorText ()
        let mutable state = initialState
        let mutable exams = student.Exams

        let selectedExam () =
            if table.SelectedRows.Count <> 1 then None
            else
                match table.SelectedRows[0].Tag with
                | :? int as index -> List.tryItem index exams |> Option.map (fun exam -> index, exam)
                | _ -> None

        let updateActions () =
            let hasSelection = (selectedExam ()).IsSome
            edit.Enabled <- hasSelection
            delete.Enabled <- hasSelection

        let apply result =
            result
            |> Result.bind (fun next ->
                commit next
                |> Result.map (fun () ->
                    state <- next
                    exams <- (state.Data.Students |> List.find (fun entry -> entry.Id = student.Id)).Exams
                    ExamsTableView.showExams table exams
                    updateActions ()
                    error.Text <- ""))

        let editSelected () =
            selectedExam ()
            |> Option.iter (fun (index, exam) ->
                showEditor window (Some exam) (fun _ _ score ->
                    State.updateExamScore student.Id index score state |> apply))

        add.Click.Add(fun _ ->
            showEditor window None (fun title date score -> State.addExam student.Id title date score state |> apply))

        edit.Click.Add(fun _ -> editSelected ())
        table.SelectionChanged.Add(fun _ -> updateActions ())
        table.CellDoubleClick.Add(fun args -> if args.RowIndex >= 0 then editSelected ())

        delete.Click.Add(fun _ ->
            selectedExam ()
            |> Option.iter (fun (index, exam) ->
                let message = sprintf "Delete the grade for %s (%s)?" exam.QuizTitle exam.QuizDate
                if MessageBox.Show(window, message, "Delete Exam", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) = DialogResult.Yes then
                    match State.deleteExam student.Id index state |> apply with
                    | Ok () -> ()
                    | Error message -> error.Text <- message))

        close.DialogResult <- DialogResult.OK
        window.CancelButton <- close
        for button in [ add; edit; delete; close ] do
            buttons.Controls.Add(button)

        let title = Theme.section student.Name
        title.MaximumSize <- Size(606, 0)
        Theme.addRow body 10 title
        Theme.addRow body 8 buttons
        Theme.addRow body 4 error
        Theme.addRow body 0 table
        ExamsTableView.showExams table exams
        updateActions ()
        window.ShowDialog(owner) |> ignore
