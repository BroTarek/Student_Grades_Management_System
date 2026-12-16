namespace StudentGradesApp.Views

open Avalonia.Controls
open Avalonia.FuncUI
open Avalonia.FuncUI.DSL
open Avalonia.FuncUI.Types
open Avalonia.Layout
open Avalonia.Media
open StudentGradesApp

module HomeView =

    let private highlightTile
        (title: string)
        (badgeBg: string)
        (badgeFg: string)
        (borderAccent: string)
        (entry: (StudentRecord * float) option)
        : IView =
        Border.create [
            Border.background Theme.bgInput
            Border.borderBrush borderAccent
            Border.borderThickness 1.2
            Border.cornerRadius 12.0
            Border.padding 16.0
            Border.child (
                match entry with
                | Some (student, avg) ->
                    let stats = Domain.calculateStatistics student.Exams
                    let statsBg = if stats = Good then Theme.successBg else Theme.dangerBg
                    let statsFg = if stats = Good then Theme.successText else Theme.dangerText

                    StackPanel.create [
                        StackPanel.spacing 8.0
                        StackPanel.children [
                            Theme.badge title badgeBg badgeFg
                            TextBlock.create [
                                TextBlock.text student.Name
                                TextBlock.fontSize 17.0
                                TextBlock.fontWeight FontWeight.Bold
                                TextBlock.foreground Theme.textPrimary
                                TextBlock.textWrapping TextWrapping.Wrap
                            ]
                            TextBlock.create [
                                TextBlock.text (sprintf "Grade %d • %s" student.Grade student.Email)
                                TextBlock.fontSize 12.0
                                TextBlock.foreground Theme.textSecondary
                                TextBlock.textWrapping TextWrapping.Wrap
                            ]
                            DockPanel.create [
                                DockPanel.margin (0.0, 4.0, 0.0, 0.0)
                                DockPanel.children [
                                    StackPanel.create [
                                        DockPanel.dock Dock.Left
                                        StackPanel.spacing 2.0
                                        StackPanel.children [
                                            TextBlock.create [
                                                TextBlock.text "AVERAGE"
                                                TextBlock.fontSize 10.0
                                                TextBlock.fontWeight FontWeight.Bold
                                                TextBlock.foreground Theme.textMuted
                                            ]
                                            TextBlock.create [
                                                TextBlock.text (sprintf "%.1f%%" avg)
                                                TextBlock.fontSize 22.0
                                                TextBlock.fontWeight FontWeight.Bold
                                                TextBlock.foreground badgeFg
                                            ]
                                        ]
                                    ]
                                    StackPanel.create [
                                        DockPanel.dock Dock.Right
                                        StackPanel.horizontalAlignment HorizontalAlignment.Right
                                        StackPanel.verticalAlignment VerticalAlignment.Bottom
                                        StackPanel.spacing 4.0
                                        StackPanel.children [
                                            Theme.badge (Domain.statusText stats) statsBg statsFg
                                            TextBlock.create [
                                                TextBlock.text (sprintf "%d exam(s)" student.Exams.Length)
                                                TextBlock.fontSize 11.0
                                                TextBlock.foreground Theme.textMuted
                                                TextBlock.horizontalAlignment HorizontalAlignment.Right
                                            ]
                                        ]
                                    ]
                                ]
                            ]
                        ]
                    ]
                | None ->
                    StackPanel.create [
                        StackPanel.spacing 6.0
                        StackPanel.children [
                            Theme.badge title badgeBg badgeFg
                            TextBlock.create [
                                TextBlock.text "No student data available."
                                TextBlock.fontSize 13.0
                                TextBlock.foreground Theme.textSecondary
                            ]
                        ]
                    ]
            )
        ] :> IView

    let private teacherAverageSummaryCard (students: StudentRecord list) : IView =
        let highest, lowest = Domain.highestAndLowestAverageStudents students

        Border.create [
            Border.background Theme.bgCard
            Border.borderBrush Theme.borderSubtle
            Border.borderThickness 1.0
            Border.cornerRadius 14.0
            Border.padding 20.0
            Border.verticalAlignment VerticalAlignment.Top
            Border.child (
                StackPanel.create [
                    StackPanel.spacing 14.0
                    StackPanel.children [
                        StackPanel.create [
                            StackPanel.spacing 4.0
                            StackPanel.children [
                                Theme.badge "CLASS EXTREMES" Theme.accentSoft "#C7D2FE"
                                TextBlock.create [
                                    TextBlock.text "Average Highlights"
                                    TextBlock.fontSize 18.0
                                    TextBlock.fontWeight FontWeight.Bold
                                    TextBlock.foreground Theme.textPrimary
                                ]
                                TextBlock.create [
                                    TextBlock.text "Highest and lowest student averages across current records."
                                    TextBlock.fontSize 12.0
                                    TextBlock.foreground Theme.textSecondary
                                    TextBlock.textWrapping TextWrapping.Wrap
                                ]
                            ]
                        ]

                        highlightTile "HIGHEST AVERAGE" Theme.successBg Theme.successText "#10B981" highest
                        highlightTile "LOWEST AVERAGE" Theme.dangerBg Theme.dangerText "#F43F5E" lowest
                    ]
                ]
            )
        ] :> IView

    let private topBar (appState: IWritable<AppState>) (user: RegisteredUser) : IView =
        Border.create [
            Border.background Theme.bgCard
            Border.borderBrush Theme.borderSubtle
            Border.borderThickness (0.0, 0.0, 0.0, 1.0)
            Border.padding (24.0, 14.0)
            Border.child (
                DockPanel.create [
                    DockPanel.children [
                        StackPanel.create [
                            DockPanel.dock Dock.Left
                            StackPanel.orientation Orientation.Horizontal
                            StackPanel.spacing 12.0
                            StackPanel.verticalAlignment VerticalAlignment.Center
                            StackPanel.children [
                                TextBlock.create [
                                    TextBlock.text "Students Grade Management"
                                    TextBlock.fontSize 18.0
                                    TextBlock.fontWeight FontWeight.Bold
                                    TextBlock.foreground Theme.textPrimary
                                    TextBlock.verticalAlignment VerticalAlignment.Center
                                ]
                                Theme.badge
                                    (sprintf "Role: %s" (Domain.roleShortName user.Role))
                                    Theme.accentSoft
                                    "#C7D2FE"
                            ]
                        ]

                        StackPanel.create [
                            DockPanel.dock Dock.Right
                            StackPanel.orientation Orientation.Horizontal
                            StackPanel.horizontalAlignment HorizontalAlignment.Right
                            StackPanel.spacing 10.0
                            StackPanel.children [
                                Theme.secondaryButton "Sign Out" true (fun () ->
                                    appState.Set(State.logout appState.Current))
                            ]
                        ]
                    ]
                ]
            )
        ] :> IView

    /// Card showing the uploaded submission file, placed under the students table.
    let private submittedFileCard (studentName: string) (file: SubmittedFile) : IView =
        Border.create [
            Border.background Theme.bgCard
            Border.borderBrush Theme.borderSubtle
            Border.borderThickness 1.0
            Border.cornerRadius 14.0
            Border.padding 20.0
            Border.child (
                StackPanel.create [
                    StackPanel.spacing 12.0
                    StackPanel.children [
                        DockPanel.create [
                            DockPanel.children [
                                Border.create [
                                    DockPanel.dock Dock.Right
                                    Border.verticalAlignment VerticalAlignment.Center
                                    Border.child (Theme.badge (sprintf "Score %.0f" file.Score) Theme.accentSoft "#C7D2FE")
                                ]
                                StackPanel.create [
                                    StackPanel.spacing 2.0
                                    StackPanel.children [
                                        TextBlock.create [
                                            TextBlock.text "Uploaded Submission"
                                            TextBlock.fontSize 16.0
                                            TextBlock.fontWeight FontWeight.Bold
                                            TextBlock.foreground Theme.textPrimary
                                        ]
                                        TextBlock.create [
                                            TextBlock.text (
                                                sprintf "%s  ·  %s  ·  %s (%s)"
                                                    studentName
                                                    file.QuizTitle
                                                    file.Attachment.FileName
                                                    (MockSubmissionModal.formatSize file.Attachment.SizeBytes)
                                            )
                                            TextBlock.fontSize 12.0
                                            TextBlock.foreground Theme.textMuted
                                            TextBlock.textWrapping TextWrapping.Wrap
                                        ]
                                    ]
                                ]
                            ]
                        ]
                        Border.create [
                            Border.background Theme.bgInput
                            Border.borderBrush Theme.borderSubtle
                            Border.borderThickness 1.0
                            Border.cornerRadius 10.0
                            Border.padding 14.0
                            Border.maxHeight 320.0
                            Border.child (
                                ScrollViewer.create [
                                    ScrollViewer.content (
                                        SelectableTextBlock.create [
                                            SelectableTextBlock.text (
                                                if System.String.IsNullOrWhiteSpace file.Attachment.Content then "(The file is empty.)"
                                                else file.Attachment.Content
                                            )
                                            SelectableTextBlock.fontSize 13.0
                                            SelectableTextBlock.lineHeight 20.0
                                            SelectableTextBlock.foreground "#E2E8F0"
                                            SelectableTextBlock.textWrapping TextWrapping.Wrap
                                        ]
                                    )
                                ]
                            )
                        ]
                    ]
                ]
            )
        ] :> IView

    let private enrollmentCodeView (appState: IWritable<AppState>) code : IView =
        Border.create [
            Border.background "#B3020617"
            Border.padding 24.0
            Border.child (
                Border.create [
                    Border.maxWidth 460.0
                    Border.horizontalAlignment HorizontalAlignment.Center
                    Border.verticalAlignment VerticalAlignment.Center
                    Border.background Theme.bgCard
                    Border.borderBrush Theme.borderAccent
                    Border.borderThickness 1.5
                    Border.cornerRadius 16.0
                    Border.padding 24.0
                    Border.child (
                        StackPanel.create [
                            StackPanel.spacing 12.0
                            StackPanel.children [
                                Theme.fieldLabel "Student Enrollment Code"
                                TextBlock.create [
                                    TextBlock.text "Give this one-time code to the student so they can activate their account."
                                    TextBlock.foreground Theme.textSecondary
                                    TextBlock.textWrapping TextWrapping.Wrap
                                ]
                                SelectableTextBlock.create [
                                    SelectableTextBlock.text code
                                    SelectableTextBlock.foreground Theme.textPrimary
                                    SelectableTextBlock.textWrapping TextWrapping.Wrap
                                ]
                                Theme.secondaryButton "Done" true (fun () ->
                                    appState.Set { appState.Current with ActiveModal = NoModal })
                            ]
                        ]
                    )
                ]
            )
        ] :> IView

    let view (appState: IWritable<AppState>) commit (showTeacherSidebar: bool) : IView =
        match appState.Current.LoggedInUser with
        | None ->
            Border.create [
                Border.background Theme.bgCanvas
                Border.child (
                    TextBlock.create [
                        TextBlock.text "Session expired. Please sign in."
                        TextBlock.foreground Theme.textPrimary
                        TextBlock.horizontalAlignment HorizontalAlignment.Center
                        TextBlock.verticalAlignment VerticalAlignment.Center
                    ]
                )
            ] :> IView
        | Some user ->
            let isAdmin = Domain.isAdmin user.Role
            let data = appState.Current.Data
            let matchedStudent = State.findStudentForUser user data.Students

            let leftColumn =
                StackPanel.create [
                    Grid.column 0
                    StackPanel.spacing 20.0
                    StackPanel.children [
                        ProfilePanel.view user matchedStudent

                        if isAdmin then
                            StudentsTableView.view appState commit

                            match data.SubmittedFile with
                            | Some file ->
                                match data.Students |> List.tryFind (fun student -> student.Id = file.StudentId) with
                                | Some student -> submittedFileCard student.Name file
                                | None -> ()
                            | None -> ()
                        else
                            ExamsTableView.view matchedStudent
                    ]
                ] :> IView

            let useSidebar = isAdmin && showTeacherSidebar

            let dashboardGrid =
                Grid.create [
                    Grid.maxWidth (if isAdmin then 1320.0 else 1060.0)
                    Grid.horizontalAlignment HorizontalAlignment.Stretch
                    Grid.margin 24.0
                    Grid.columnDefinitions (if useSidebar then "*, 310" else "*")
                    Grid.rowDefinitions (if isAdmin && not useSidebar then "Auto, Auto" else "Auto")
                    Grid.columnSpacing 20.0
                    Grid.rowSpacing 20.0
                    Grid.children [
                        leftColumn
                        if isAdmin then
                            Border.create [
                                Grid.column (if useSidebar then 1 else 0)
                                Grid.row (if useSidebar then 0 else 1)
                                Border.child (teacherAverageSummaryCard data.Students)
                            ] :> IView
                    ]
                ]

            let mainContent =
                DockPanel.create [
                    DockPanel.background Theme.bgCanvas
                    DockPanel.children [
                        Border.create [
                            DockPanel.dock Dock.Top
                            Border.child (topBar appState user)
                        ]
                        ScrollViewer.create [
                            ScrollViewer.content dashboardGrid
                        ]
                    ]
                ] :> IView

            let modalOverlay : IView list =
                match isAdmin, appState.Current.ActiveModal with
                | false, _ | _, NoModal -> []
                | true, AddStudentModal ->
                    [ ContentControl.create [
                          ContentControl.content (StudentModals.view appState commit None)
                      ] :> IView ]
                | true, EditStudentModal student ->
                    [ ContentControl.create [
                          ContentControl.content (StudentModals.view appState commit (Some student))
                      ] :> IView ]
                | true, EnrollmentCodeModal code -> [ enrollmentCodeView appState code ]
                | true, MockSubmissionModal ->
                    [ ContentControl.create [
                          ContentControl.content (MockSubmissionModal.view appState commit)
                      ] :> IView ]

            Grid.create [
                Grid.children (mainContent :: modalOverlay)
            ] :> IView
