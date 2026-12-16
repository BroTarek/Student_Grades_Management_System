namespace StudentGradesApp.Views

open System
open System.Globalization
open System.IO
open Avalonia
open Avalonia.Controls
open Avalonia.FuncUI
open Avalonia.FuncUI.DSL
open Avalonia.Input
open Avalonia.Layout
open Avalonia.Media
open Avalonia.Platform.Storage
open Avalonia.Threading
open StudentGradesApp

module MockSubmissionModal =

    /// Largest file the modal will load (1 MB).
    let private maxFileBytes = 1024L * 1024L

    let private allowedExtensions = [ ".txt"; ".md"; ".fs"; ".fsx"; ".csv" ]

    let formatSize (bytes: int64) =
        if bytes < 1024L then sprintf "%d B" bytes
        elif bytes < 1024L * 1024L then sprintf "%.1f KB" (float bytes / 1024.0)
        else sprintf "%.1f MB" (float bytes / (1024.0 * 1024.0))

    /// Reads a submission file from disk using the .NET file API.
    let private readSubmissionFile (path: string) : Async<Result<SubmissionAttachment, string>> =
        async {
            try
                let info = FileInfo(path)
                if not info.Exists then
                    return Error "The selected file no longer exists."
                elif not (allowedExtensions |> List.contains (info.Extension.ToLowerInvariant())) then
                    return Error(sprintf "Unsupported file type. Allowed: %s" (String.Join(", ", allowedExtensions)))
                elif info.Length > maxFileBytes then
                    return Error(sprintf "File is too large (%s). Maximum is 1 MB." (formatSize info.Length))
                else
                    let! content = File.ReadAllTextAsync(info.FullName) |> Async.AwaitTask
                    return
                        Ok
                            { FileName = info.Name
                              SizeBytes = info.Length
                              Content = content }
            with ex ->
                return Error(sprintf "Could not read the file: %s" ex.Message)
        }

    let view (appState: IWritable<AppState>) commit : Component =
        Component(fun ctx ->
            let gradeInput = ctx.useState ""
            let errorMessage = ctx.useState<string option> None
            let attachedFile = ctx.useState<SubmissionAttachment option> None
            let isLoadingFile = ctx.useState false
            let data = appState.Current.Data
            let sample = Domain.constantMockSubmission
            let student =
                match data.SubmittedFile with
                | Some file -> data.Students |> List.tryFind (fun student -> student.Id = file.StudentId)
                | None ->
                    data.Students
                    |> List.tryFind (fun student -> String.Equals(student.Email, sample.StudentEmail, StringComparison.OrdinalIgnoreCase))

            let submission =
                match student with
                | Some student ->
                    { sample with StudentName = student.Name; StudentEmail = student.Email; Grade = student.Grade }
                | None -> sample

            let closeModal () =
                appState.Set { appState.Current with ActiveModal = NoModal }

            let pickFile (source: obj) =
                match source with
                | :? Visual as visual when not isLoadingFile.Current ->
                    match TopLevel.GetTopLevel visual with
                    | null -> errorMessage.Set(Some "File picker is not available.")
                    | topLevel ->
                        isLoadingFile.Set true
                        errorMessage.Set None

                        async {
                            try
                                let options =
                                    FilePickerOpenOptions(
                                        Title = "Select the student's submission file",
                                        AllowMultiple = false,
                                        FileTypeFilter =
                                            [| FilePickerFileType(
                                                   "Text submissions",
                                                   Patterns = (allowedExtensions |> List.map (fun ext -> "*" + ext))
                                               ) |]
                                    )

                                let! files = topLevel.StorageProvider.OpenFilePickerAsync(options) |> Async.AwaitTask
                                if files.Count > 0 then
                                    let! result =
                                        match files.[0].TryGetLocalPath() with
                                        | null -> async.Return(Error "Only files on this computer can be attached.")
                                        | path -> readSubmissionFile path

                                    Dispatcher.UIThread.Post(fun () ->
                                        match result with
                                        | Ok file -> attachedFile.Set(Some file)
                                        | Error message ->
                                            attachedFile.Set None
                                            errorMessage.Set(Some message))
                            with _ ->
                                Dispatcher.UIThread.Post(fun () -> errorMessage.Set(Some "Could not open the file picker."))

                            Dispatcher.UIThread.Post(fun () -> isLoadingFile.Set false)
                        }
                        |> Async.StartImmediate
                | _ -> ()

            let handleSubmit () =
                match attachedFile.Current with
                | _ when isLoadingFile.Current -> ()
                | None -> errorMessage.Set(Some "Please attach the student's submission file before grading.")
                | Some file ->
                    match Double.TryParse(gradeInput.Current.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture) with
                    | true, score ->
                        match State.submitMockGrade score file appState.Current |> Result.bind commit with
                        | Ok () -> ()
                        | Error message -> errorMessage.Set(Some message)
                    | false, _ -> errorMessage.Set(Some "Please enter a valid numeric grade between 0 and 100.")

            Border.create [
                Border.background "#B3020617"
                Border.padding 24.0
                Border.child (
                    Border.create [
                        Border.maxWidth 600.0
                        Border.horizontalAlignment HorizontalAlignment.Center
                        Border.verticalAlignment VerticalAlignment.Center
                        Border.background Theme.bgCard
                        Border.borderBrush Theme.borderAccent
                        Border.borderThickness 1.5
                        Border.cornerRadius 16.0
                        Border.padding 28.0
                        Border.child (
                            StackPanel.create [
                                StackPanel.spacing 16.0
                                StackPanel.onKeyDown (fun e ->
                                    if e.Key = Key.Escape then
                                        closeModal ()
                                        e.Handled <- true)
                                StackPanel.children [
                                    StackPanel.create [
                                        StackPanel.spacing 6.0
                                        StackPanel.children [
                                            Theme.badge "MOCK STUDENT SUBMISSION" Theme.accentSoft "#C7D2FE"
                                            TextBlock.create [
                                                TextBlock.text submission.QuizTitle
                                                TextBlock.fontSize 20.0
                                                TextBlock.fontWeight FontWeight.Bold
                                                TextBlock.foreground Theme.textPrimary
                                                TextBlock.textWrapping TextWrapping.Wrap
                                            ]
                                        ]
                                    ]

                                    Border.create [
                                        Border.background Theme.bgInput
                                        Border.borderBrush Theme.borderSubtle
                                        Border.borderThickness 1.0
                                        Border.cornerRadius 10.0
                                        Border.padding 14.0
                                        Border.child (
                                            Grid.create [
                                                Grid.columnDefinitions "*, *, *, *"
                                                Grid.columnSpacing 10.0
                                                Grid.children [
                                                    StackPanel.create [
                                                        Grid.column 0
                                                        StackPanel.spacing 2.0
                                                        StackPanel.children [
                                                            TextBlock.create [ TextBlock.text "STUDENT"; TextBlock.fontSize 10.0; TextBlock.foreground Theme.textMuted; TextBlock.fontWeight FontWeight.Bold ]
                                                            TextBlock.create [ TextBlock.text submission.StudentName; TextBlock.fontSize 13.0; TextBlock.foreground Theme.textPrimary; TextBlock.fontWeight FontWeight.SemiBold ]
                                                        ]
                                                    ]
                                                    StackPanel.create [
                                                        Grid.column 1
                                                        StackPanel.spacing 2.0
                                                        StackPanel.children [
                                                            TextBlock.create [ TextBlock.text "EMAIL"; TextBlock.fontSize 10.0; TextBlock.foreground Theme.textMuted; TextBlock.fontWeight FontWeight.Bold ]
                                                            TextBlock.create [ TextBlock.text submission.StudentEmail; TextBlock.fontSize 12.0; TextBlock.foreground Theme.textSecondary; TextBlock.textWrapping TextWrapping.Wrap ]
                                                        ]
                                                    ]
                                                    StackPanel.create [
                                                        Grid.column 2
                                                        StackPanel.spacing 2.0
                                                        StackPanel.children [
                                                            TextBlock.create [ TextBlock.text "GRADE"; TextBlock.fontSize 10.0; TextBlock.foreground Theme.textMuted; TextBlock.fontWeight FontWeight.Bold ]
                                                            TextBlock.create [ TextBlock.text (sprintf "Grade %d" submission.Grade); TextBlock.fontSize 13.0; TextBlock.foreground Theme.textPrimary; TextBlock.fontWeight FontWeight.SemiBold ]
                                                        ]
                                                    ]
                                                    StackPanel.create [
                                                        Grid.column 3
                                                        StackPanel.spacing 2.0
                                                        StackPanel.children [
                                                            TextBlock.create [ TextBlock.text "DATE"; TextBlock.fontSize 10.0; TextBlock.foreground Theme.textMuted; TextBlock.fontWeight FontWeight.Bold ]
                                                            TextBlock.create [ TextBlock.text submission.QuizDate; TextBlock.fontSize 13.0; TextBlock.foreground Theme.textSecondary ]
                                                        ]
                                                    ]
                                                ]
                                            ]
                                        )
                                    ]

                                    StackPanel.create [
                                        StackPanel.spacing 6.0
                                        StackPanel.children [
                                            Theme.fieldLabel "Submission File"
                                            Grid.create [
                                                Grid.columnDefinitions "*, Auto"
                                                Grid.columnSpacing 10.0
                                                Grid.children [
                                                    Border.create [
                                                        Grid.column 0
                                                        Border.background Theme.bgInput
                                                        Border.borderBrush Theme.borderSubtle
                                                        Border.borderThickness 1.0
                                                        Border.cornerRadius 8.0
                                                        Border.padding (12.0, 10.0)
                                                        Border.child (
                                                            TextBlock.create [
                                                                TextBlock.text (
                                                                    match attachedFile.Current with
                                                                    | _ when isLoadingFile.Current -> "Selecting file..."
                                                                    | Some file -> sprintf "%s  (%s)" file.FileName (formatSize file.SizeBytes)
                                                                    | None -> "No file attached"
                                                                )
                                                                TextBlock.fontSize 13.0
                                                                TextBlock.foreground (
                                                                    if attachedFile.Current.IsSome then Theme.textPrimary
                                                                    else Theme.textMuted
                                                                )
                                                                TextBlock.textTrimming TextTrimming.CharacterEllipsis
                                                                TextBlock.verticalAlignment VerticalAlignment.Center
                                                            ]
                                                        )
                                                    ]
                                                    Button.create [
                                                        Grid.column 1
                                                        Button.content (if attachedFile.Current.IsSome then "Change File" else "Attach File")
                                                        Button.isEnabled (not isLoadingFile.Current)
                                                        Button.padding (14.0, 10.0)
                                                        Button.cornerRadius 8.0
                                                        Button.background Theme.bgElevated
                                                        Button.foreground Theme.textPrimary
                                                        Button.borderBrush Theme.borderSubtle
                                                        Button.borderThickness 1.0
                                                        Button.onClick (fun e -> pickFile e.Source)
                                                    ]
                                                ]
                                            ]
                                            match attachedFile.Current with
                                            | Some file ->
                                                Border.create [
                                                    Border.background Theme.bgInput
                                                    Border.borderBrush Theme.borderSubtle
                                                    Border.borderThickness 1.0
                                                    Border.cornerRadius 10.0
                                                    Border.padding 14.0
                                                    Border.maxHeight 200.0
                                                    Border.child (
                                                        ScrollViewer.create [
                                                            ScrollViewer.content (
                                                                TextBlock.create [
                                                                    TextBlock.text (
                                                                        if String.IsNullOrWhiteSpace file.Content then "(The file is empty.)"
                                                                        else file.Content
                                                                    )
                                                                    TextBlock.fontSize 13.0
                                                                    TextBlock.lineHeight 20.0
                                                                    TextBlock.foreground "#E2E8F0"
                                                                    TextBlock.textWrapping TextWrapping.Wrap
                                                                ]
                                                            )
                                                        ]
                                                    )
                                                ] :> Avalonia.FuncUI.Types.IView
                                            | None ->
                                                TextBlock.create [
                                                    TextBlock.text "Accepted: .txt, .md, .fs, .fsx, .csv (max 1 MB)"
                                                    TextBlock.fontSize 11.0
                                                    TextBlock.foreground Theme.textMuted
                                                ]
                                        ]
                                    ]

                                    Theme.errorBanner errorMessage.Current

                                    StackPanel.create [
                                        StackPanel.spacing 6.0
                                        StackPanel.children [
                                            Theme.fieldLabel "Assign Grade (0 - 100, Pass >= 50)"
                                            Theme.styledTextBox "e.g. 85" gradeInput.Current gradeInput.Set
                                        ]
                                    ]

                                    StackPanel.create [
                                        StackPanel.orientation Orientation.Horizontal
                                        StackPanel.horizontalAlignment HorizontalAlignment.Right
                                        StackPanel.spacing 10.0
                                        StackPanel.children [
                                            Theme.secondaryButton "Cancel" true closeModal
                                            Theme.primaryButton "Submit Grade" (attachedFile.Current.IsSome && not isLoadingFile.Current) handleSubmit
                                        ]
                                    ]
                                ]
                            ]
                        )
                    ]
                )
            ]
        )
