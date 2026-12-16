namespace StudentGradesApp.Views

open Avalonia.Controls
open Avalonia.FuncUI
open Avalonia.FuncUI.DSL
open Avalonia.Layout
open Avalonia.Media
open StudentGradesApp

module RegistrationView =

    let view (appState: IWritable<AppState>) commit : Component =
        Component(fun ctx ->
            let name = ctx.useState ""
            let email = ctx.useState ""
            let code = ctx.useState ""
            let password = ctx.useState ""
            let showPassword = ctx.useState false
            let errorMessage = ctx.useState<string option> None
            let isSetup = Option.isNone appState.Current.Data.Teacher

            let handleSubmit () =
                let result =
                    if isSetup then
                        State.setupTeacher name.Current email.Current password.Current appState.Current
                    else
                        State.registerStudent email.Current code.Current password.Current appState.Current

                match result |> Result.bind commit with
                | Ok () -> ()
                | Error message -> errorMessage.Set(Some message)

            Border.create [
                Border.background Theme.bgCanvas
                Border.padding 24.0
                Border.child (
                    ScrollViewer.create [
                        ScrollViewer.content (
                            Border.create [
                                Border.maxWidth 480.0
                                Border.horizontalAlignment HorizontalAlignment.Center
                                Border.verticalAlignment VerticalAlignment.Center
                                Border.background Theme.bgCard
                                Border.borderBrush Theme.borderSubtle
                                Border.borderThickness 1.0
                                Border.cornerRadius 16.0
                                Border.padding 32.0
                                Border.child (
                                    StackPanel.create [
                                        StackPanel.spacing 16.0
                                        StackPanel.children [
                                            StackPanel.create [
                                                StackPanel.spacing 6.0
                                                StackPanel.children [
                                                    TextBlock.create [
                                                        TextBlock.text (if isSetup then "Set Up Teacher Account" else "Activate Student Account")
                                                        TextBlock.fontSize 24.0
                                                        TextBlock.fontWeight FontWeight.Bold
                                                        TextBlock.foreground Theme.textPrimary
                                                    ]
                                                    TextBlock.create [
                                                        TextBlock.text (
                                                            if isSetup then "Create the teacher account for this installation."
                                                            else "Use your student email and the enrollment code from your teacher."
                                                        )
                                                        TextBlock.fontSize 13.0
                                                        TextBlock.foreground Theme.textSecondary
                                                        TextBlock.textWrapping TextWrapping.Wrap
                                                    ]
                                                ]
                                            ]

                                            Theme.errorBanner errorMessage.Current

                                            if isSetup then
                                                StackPanel.create [
                                                    StackPanel.spacing 6.0
                                                    StackPanel.children [
                                                        Theme.fieldLabel "Name"
                                                        Theme.styledTextBox "Enter your full name" name.Current name.Set
                                                    ]
                                                ]
                                            else
                                                StackPanel.create [
                                                    StackPanel.spacing 6.0
                                                    StackPanel.children [
                                                        Theme.fieldLabel "Enrollment Code"
                                                        Theme.styledTextBox "Enter the enrollment code" code.Current code.Set
                                                    ]
                                                ]

                                            StackPanel.create [
                                                StackPanel.spacing 6.0
                                                StackPanel.children [
                                                    Theme.fieldLabel "Email"
                                                    Theme.styledTextBox "name@example.com" email.Current email.Set
                                                ]
                                            ]

                                            StackPanel.create [
                                                StackPanel.spacing 6.0
                                                StackPanel.children [
                                                    Theme.fieldLabel "Password"
                                                    Theme.passwordInputWithToggle
                                                        "Enter your password"
                                                        password.Current
                                                        showPassword.Current
                                                        password.Set
                                                        (fun () -> showPassword.Set(not showPassword.Current))
                                                ]
                                            ]

                                            Button.create [
                                                Button.margin (0.0, 6.0, 0.0, 0.0)
                                                Button.padding (16.0, 12.0)
                                                Button.cornerRadius 8.0
                                                Button.horizontalAlignment HorizontalAlignment.Stretch
                                                Button.horizontalContentAlignment HorizontalAlignment.Center
                                                Button.background Theme.accentPrimary
                                                Button.foreground "#FFFFFF"
                                                Button.fontSize 15.0
                                                Button.fontWeight FontWeight.SemiBold
                                                Button.content (if isSetup then "Create Teacher Account" else "Activate Account")
                                                Button.onClick (fun _ -> handleSubmit ())
                                            ]
                                            if not isSetup then
                                                Theme.secondaryButton "Back to Sign In" true (fun () ->
                                                    appState.Set(State.logout appState.Current))
                                        ]
                                    ]
                                )
                            ]
                        )
                    ]
                )
            ]
        )
