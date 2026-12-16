namespace StudentGradesApp.Views

open StudentGradesApp

module LoginView =

    let view state navigate =
        let page, form = Theme.authPage ()
        let email = Theme.input "Email"
        let password, reveal = Theme.passwordInput "Password"
        let error = Theme.errorText ()
        let submit = Theme.button "Sign In" true
        let enroll = Theme.button "Activate Student Account" false
        let buttons = Theme.actions ()

        submit.Click.Add(fun _ ->
            match State.loginUser email.Text password.Text state with
            | Ok next -> navigate next
            | Error message -> error.Text <- message)

        enroll.Click.Add(fun _ -> navigate (State.goToRegistration state))
        buttons.Controls.Add(submit)
        buttons.Controls.Add(enroll)

        Theme.heading "Student Grades Management" |> Theme.addRow form 6
        Theme.label "Sign in as a teacher or student." |> Theme.addRow form 22
        Theme.label "Email" |> Theme.addRow form 4
        Theme.addRow form 12 email
        Theme.label "Password" |> Theme.addRow form 4
        Theme.addRow form 3 password
        Theme.addRow form 8 reveal
        Theme.addRow form 8 error
        Theme.addRow form 0 buttons
        page, submit
