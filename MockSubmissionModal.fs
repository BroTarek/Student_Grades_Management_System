namespace StudentGradesApp.Views

open System
open System.Globalization
open System.IO
open System.Windows.Forms
open StudentGradesApp

module MockSubmissionModal =

    let private maxFileBytes = 1024L * 1024L
    let private allowedExtensions = [ ".txt"; ".md"; ".fs"; ".fsx"; ".csv" ]

    let formatSize (bytes: int64) =
        if bytes < 1024L then sprintf "%d B" bytes
        elif bytes < 1024L * 1024L then sprintf "%.1f KB" (float bytes / 1024.0)
        else sprintf "%.1f MB" (float bytes / (1024.0 * 1024.0))

    let private readSubmission path =
        try
            if not (List.contains (Path.GetExtension(path: string).ToLowerInvariant()) allowedExtensions) then
                Error "Select a TXT, Markdown, F#, or CSV file."
            else
                use file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read)
                if file.Length > maxFileBytes then
                    Error "The file is too large. The limit is 1 MB."
                else
                    use reader = new StreamReader(file)
                    Ok
                        { FileName = Path.GetFileName path
                          SizeBytes = file.Length
                          Content = reader.ReadToEnd() }
        with
        | :? IOException
        | :? UnauthorizedAccessException -> Error "The selected file could not be read."

    let previewBox height =
        new TextBox(
            AccessibleName = "Submission contents",
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Height = height
        )

    let displayContent content =
        if String.IsNullOrWhiteSpace content then "(The file is empty.)" else content

    let show owner (state: AppState) commit =
        let window, body = Theme.dialog "Grade Mock Submission" 550
        use window = window
        let sample = Domain.constantMockSubmission
        let student =
            match state.Data.SubmittedFile with
            | Some file -> state.Data.Students |> List.tryFind (fun student -> student.Id = file.StudentId)
            | None ->
                state.Data.Students
                |> List.tryFind (fun student -> String.Equals(student.Email, sample.StudentEmail, StringComparison.OrdinalIgnoreCase))

        let name, email, grade =
            match student with
            | Some current -> current.Name, current.Email, current.Grade
            | None -> sample.StudentName, sample.StudentEmail, sample.Grade

        let mutable attachment: SubmissionAttachment option = None
        let fileName = Theme.label "No file attached"
        fileName.AutoEllipsis <- true
        fileName.AutoSize <- false
        let preview = previewBox 130
        let score = Theme.input "Score out of 100"
        let error = Theme.errorText ()
        let attach = Theme.button "Attach File" false
        let submit = Theme.button "Submit Grade" true
        let cancel = Theme.button "Cancel" false
        let buttons = Theme.actions ()
        submit.Enabled <- false

        attach.Click.Add(fun _ ->
            let patterns = allowedExtensions |> List.map (fun extension -> "*" + extension) |> String.concat ";"
            use picker = new OpenFileDialog(Title = "Select the student's submission", Filter = "Text submissions|" + patterns)
            if picker.ShowDialog(window) = DialogResult.OK then
                match readSubmission picker.FileName with
                | Ok file ->
                    attachment <- Some file
                    fileName.Text <- sprintf "%s (%s)" file.FileName (formatSize file.SizeBytes)
                    preview.Text <- displayContent file.Content
                    attach.Text <- "Change File"
                    submit.Enabled <- true
                    error.Text <- ""
                | Error message ->
                    attachment <- None
                    fileName.Text <- "No file attached"
                    preview.Text <- ""
                    attach.Text <- "Attach File"
                    submit.Enabled <- false
                    error.Text <- message)

        submit.Click.Add(fun _ ->
            match attachment, Double.TryParse(score.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture) with
            | Some file, (true, value) ->
                match State.submitMockGrade value file state |> Result.bind commit with
                | Ok () -> window.DialogResult <- DialogResult.OK
                | Error message -> error.Text <- message
            | _ -> error.Text <- "Attach a file and enter a numeric grade between 0 and 100.")

        cancel.DialogResult <- DialogResult.Cancel
        window.AcceptButton <- submit
        window.CancelButton <- cancel
        buttons.Controls.Add(submit)
        buttons.Controls.Add(cancel)

        Theme.section sample.QuizTitle |> Theme.addRow body 6
        Theme.label (sprintf "%s   |   Grade %d   |   %s" name grade sample.QuizDate) |> Theme.addRow body 4
        Theme.label email |> Theme.addRow body 14
        Theme.addRow body 6 attach
        Theme.addRow body 4 fileName
        Theme.addRow body 10 preview
        Theme.label "Score from 0 to 100. A score of 50 passes." |> Theme.addRow body 4
        Theme.addRow body 6 score
        Theme.addRow body 8 error
        Theme.addRow body 0 buttons
        window.ShowDialog(owner) |> ignore
