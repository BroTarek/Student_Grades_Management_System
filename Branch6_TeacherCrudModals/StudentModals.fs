namespace StudentGradesApp.Views

open System.Drawing
open System.Windows.Forms
open StudentGradesApp

module StudentModals =

    let show owner state commit (editingStudent: StudentRecord option) =
        let title = if editingStudent.IsSome then "Edit Student" else "Add Student"
        let window, body = Theme.dialog title 425
        use window = window
        let name = Theme.input "Student name"
        let email = Theme.input "Student email"
        let grade = new ComboBox(AccessibleName = "Grade level", DropDownStyle = ComboBoxStyle.DropDownList)
        let error = Theme.errorText ()
        let submit = Theme.button (if editingStudent.IsSome then "Save Changes" else "Add Student") true
        let cancel = Theme.button "Cancel" false
        let buttons = Theme.actions ()

        grade.Items.AddRange([| for value in 1..12 -> box value |])
        grade.SelectedIndex <- 0

        match editingStudent with
        | Some student ->
            name.Text <- student.Name
            email.Text <- student.Email
            grade.SelectedItem <- box student.Grade
        | None -> ()

        submit.Click.Add(fun _ ->
            let gradeLevel = unbox<int> grade.SelectedItem
            let result =
                match editingStudent with
                | Some student -> State.updateStudent student.Id name.Text email.Text gradeLevel state
                | None -> State.addStudent name.Text email.Text gradeLevel state

            match result |> Result.bind commit with
            | Ok () -> window.DialogResult <- DialogResult.OK
            | Error message -> error.Text <- message)

        cancel.DialogResult <- DialogResult.Cancel
        window.AcceptButton <- submit
        window.CancelButton <- cancel
        buttons.Controls.Add(submit)
        buttons.Controls.Add(cancel)

        Theme.section title |> Theme.addRow body 12
        Theme.label "Name" |> Theme.addRow body 4
        Theme.addRow body 10 name
        Theme.label "Email" |> Theme.addRow body 4
        Theme.addRow body 10 email
        Theme.label "Grade level" |> Theme.addRow body 4
        Theme.addRow body 9 grade
        Theme.addRow body 8 error
        Theme.addRow body 0 buttons
        window.ShowDialog(owner) |> ignore

    let showEnrollment owner code =
        let window, body = Theme.dialog "Student Enrollment Code" 450
        use window = window
        let instructions = Theme.label "Give this one-time code to the student so they can activate their account."
        instructions.MaximumSize <- Size(396, 0)
        let codeField = Theme.input "Enrollment code"
        codeField.Text <- code
        codeField.ReadOnly <- true
        let copy = Theme.button "Copy Code" true
        let close = Theme.button "Done" false
        let buttons = Theme.actions ()

        copy.Click.Add(fun _ -> codeField.SelectAll(); codeField.Copy())
        close.DialogResult <- DialogResult.OK
        window.AcceptButton <- close
        window.CancelButton <- close
        buttons.Controls.Add(copy)
        buttons.Controls.Add(close)
        Theme.addRow body 12 instructions
        Theme.addRow body 12 codeField
        Theme.addRow body 0 buttons
        window.ShowDialog(owner) |> ignore
