namespace StudentGradesApp

open Avalonia
open Avalonia.Controls
open Avalonia.Controls.ApplicationLifetimes
open Avalonia.FuncUI
open Avalonia.FuncUI.DSL
open Avalonia.FuncUI.Hosts
open Avalonia.Themes.Fluent
open StudentGradesApp.Views

module RootView =

    let view initialState save : Component =
        Component(fun ctx ->
            let appState = ctx.useState initialState
            let showTeacherSidebar = ctx.useState false

            let commit nextState =
                save nextState.Data |> Result.map (fun () -> appState.Set nextState)

            match appState.Current.CurrentScreen with
            | Registration ->
                ContentControl.create [
                    ContentControl.content (RegistrationView.view appState commit)
                ]
            | Login ->
                ContentControl.create [
                    ContentControl.content (LoginView.view appState)
                ]
            | Home ->
                ContentControl.create [
                    ContentControl.onSizeChanged (fun args ->
                        // Leave enough room for the directory and its actions beside the summary.
                        let showSidebar = args.NewSize.Width >= 1160.0
                        if showSidebar <> showTeacherSidebar.Current then
                            showTeacherSidebar.Set showSidebar)
                    ContentControl.content (HomeView.view appState commit showTeacherSidebar.Current)
                ]
        )

type MainWindow() as this =
    inherit HostWindow()

    do
        base.Title <- "Students Grade Management"
        base.Width <- 1080.0
        base.Height <- 740.0
        base.MinWidth <- 820.0
        base.MinHeight <- 580.0
        base.WindowStartupLocation <- WindowStartupLocation.CenterScreen
        match Storage.openStore Storage.localDirectory with
        | Ok (fileLock, initialState) ->
            this.Closed.Add(fun _ -> fileLock.Dispose())
            this.Content <- RootView.view initialState (Storage.save Storage.localDirectory)
        | Error message ->
            this.Content <-
                TextBlock.create [
                    TextBlock.margin 24.0
                    TextBlock.textWrapping Avalonia.Media.TextWrapping.Wrap
                    TextBlock.text message
                ]

type App() =
    inherit Application()

    override this.Initialize() =
        this.Styles.Add(FluentTheme())
        this.RequestedThemeVariant <- Styling.ThemeVariant.Dark

    override this.OnFrameworkInitializationCompleted() =
        match this.ApplicationLifetime with
        | :? IClassicDesktopStyleApplicationLifetime as desktopLifetime ->
            desktopLifetime.MainWindow <- MainWindow()
        | _ -> ()

module Program =

    [<EntryPoint>]
    let main (args: string[]) =
        if args |> Array.contains "--test" then
            Tests.runAll ()
        else
            AppBuilder
                .Configure<App>()
                .UsePlatformDetect()
                .UseSkia()
                .StartWithClassicDesktopLifetime(args)
