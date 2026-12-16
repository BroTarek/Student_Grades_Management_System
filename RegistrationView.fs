namespace StudentGradesApp.Views

open System.Drawing
open StudentGradesApp

module RegistrationView =

    let view (state: AppState) navigate commit =
        let page, form = Theme.authPage ()
        let isSetup = Option.isNone state.Data.Teacher
        let name = Theme.input "Name"
        let email = Theme.input "Email"
        let code = Theme.input "Enrollment Code"
        let password, reveal = Theme.passwordInput "Password"
        let error = Theme.errorText ()
        let submit = Theme.button (if isSetup then "Create Teacher Account" else "Activate Account") true
        let buttons = Theme.actions ()

        submit.Click.Add(fun _ ->
            let result =
                if isSetup then State.setupTeacher name.Text email.Text password.Text state
                else State.registerStudent email.Text code.Text password.Text state

            match result |> Result.bind commit with
            | Ok () -> ()
            | Error message -> error.Text <- message)

        buttons.Controls.Add(submit)
        if not isSetup then
            let back = Theme.button "Back to Sign In" false
            back.Click.Add(fun _ -> navigate (State.logout state))
            buttons.Controls.Add(back)

        let description =
            Theme.label (
                if isSetup then "Create the teacher account for this installation."
                else "Use your student email and the one-time code from your teacher."
            )
        description.MaximumSize <- Size(400, 0)

        Theme.heading (if isSetup then "Set Up Teacher Account" else "Activate Student Account") |> Theme.addRow form 6
        Theme.addRow form 18 description
        if isSetup then
            Theme.label "Name" |> Theme.addRow form 4
            Theme.addRow form 12 name

        Theme.label "Email" |> Theme.addRow form 4
        Theme.addRow form 12 email

        if not isSetup then
            Theme.label "Enrollment Code" |> Theme.addRow form 4
            Theme.addRow form 12 code

        Theme.label "Password" |> Theme.addRow form 4
        Theme.addRow form 3 password
        Theme.addRow form 8 reveal
        Theme.addRow form 8 error
        Theme.addRow form 0 buttons
        page, submit
