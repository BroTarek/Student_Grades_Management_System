namespace StudentGradesApp

open System
open System.Drawing
open System.Windows.Forms
open StudentGradesApp.Views

type MainWindow(initialState: AppState, save: SchoolData -> Result<unit, string>) as this =
    inherit Form()

    let mutable state = initialState

    let rec render () =
        let navigate next =
            state <- next
            this.BeginInvoke(MethodInvoker(render)) |> ignore

        let commit next =
            save next.Data |> Result.map (fun () -> navigate next)

        let page, submit =
            match state.CurrentScreen, state.LoggedInUser with
            | Home, Some user ->
                HomeView.view this state user navigate commit :> Control, None
            | Registration, _ ->
                let page, button = RegistrationView.view state navigate commit
                page :> Control, Some button
            | _ ->
                let page, button = LoginView.view state navigate
                page :> Control, Some button

        this.SuspendLayout()
        this.AcceptButton <- null
        if this.Controls.Count > 0 then
            let previous = this.Controls[0]
            this.Controls.Remove(previous)
            previous.Dispose()

        this.Controls.Add(page)
        match submit with
        | Some button -> this.AcceptButton <- button
        | None -> ()
        this.ResumeLayout(true)

    do
        this.Text <- "Student Grades Management"
        this.ClientSize <- Size(1060, 700)
        this.MinimumSize <- Size(850, 650)
        this.StartPosition <- FormStartPosition.CenterScreen
        this.AutoScaleMode <- AutoScaleMode.Dpi
        this.AutoScaleDimensions <- SizeF(96.0f, 96.0f)
        this.Font <- SystemFonts.MessageBoxFont
        this.ForeColor <- Theme.ink
        render ()

module Program =

    [<STAThread; EntryPoint>]
    let main (args: string[]) =
        if args |> Array.contains "--test" then
            Tests.runAll ()
        else
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2) |> ignore
            Application.EnableVisualStyles()
            Application.SetCompatibleTextRenderingDefault(false)

            match Storage.openStore Storage.localDirectory with
            | Ok (fileLock, state) ->
                use fileLock = fileLock
                use window = new MainWindow(state, Storage.save Storage.localDirectory)
                Application.Run(window)
                0
            | Error message ->
                MessageBox.Show(message, "Student Grades Management", MessageBoxButtons.OK, MessageBoxIcon.Error) |> ignore
                1
