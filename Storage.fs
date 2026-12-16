namespace StudentGradesApp

open System
open System.IO
open System.Text.Json

module Storage =

    let localDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StudentGradesApp")

    let private dataPath directory = Path.Combine(directory, "school.json")

    let private ownerOnly = UnixFileMode.UserRead ||| UnixFileMode.UserWrite
    let private jsonOptions = JsonSerializerOptions(RespectRequiredConstructorParameters = true)

    let private load path =
        try
            use file = File.OpenRead(path)
            let data = JsonSerializer.Deserialize<SchoolData>(file, jsonOptions)

            if isNull (box data) || data.Version <> State.initialState.Data.Version then
                Error "The saved data format is unsupported."
            else
                Ok (State.start data)
        with
        | :? FileNotFoundException -> Ok State.initialState
        | :? JsonException -> Error "The saved data could not be read. Check school.json in the app data folder."

    let openStore (directory: string) =
        try
            if OperatingSystem.IsWindows() then
                Directory.CreateDirectory(directory) |> ignore
            else
                Directory.CreateDirectory(directory, ownerOnly ||| UnixFileMode.UserExecute) |> ignore

            let lockOptions = FileStreamOptions(Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.None)
            if not (OperatingSystem.IsWindows()) then
                lockOptions.UnixCreateMode <- ownerOnly

            let fileLock = new FileStream(Path.Combine(directory, "school.lock"), lockOptions)

            try
                match load (dataPath directory) with
                | Ok state -> Ok (fileLock, state)
                | Error message ->
                    fileLock.Dispose()
                    Error message
            with _ ->
                fileLock.Dispose()
                reraise ()
        with
        | :? IOException -> Error "Could not open saved data. Close any other copy of the app and check the app data folder."
        | :? UnauthorizedAccessException -> Error "The app data folder is not accessible."

    let save directory (data: SchoolData) =
        let temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp")
        try
            try
                let options = FileStreamOptions(Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None)
                if not (OperatingSystem.IsWindows()) then
                    options.UnixCreateMode <- ownerOnly

                do
                    use file = new FileStream(temporary, options)
                    JsonSerializer.Serialize(file, data, jsonOptions)
                    file.Flush(true)

                File.Move(temporary, dataPath directory, true)
                Ok ()
            with
            | :? IOException
            | :? UnauthorizedAccessException ->
                Error "Changes could not be saved. Check the app data folder and try again."
        finally
            try File.Delete(temporary) with
            | :? IOException
            | :? UnauthorizedAccessException -> ()
