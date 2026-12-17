namespace StudentGradesApp

open System
open System.Globalization
open System.Security.Cryptography
open System.Text
open System.Text.Json.Serialization

type ModalState =
    | NoModal
    | AddStudentModal
    | EditStudentModal of StudentRecord
    | EnrollmentCodeModal of code: string
    | MockSubmissionModal

type SubmissionAttachment =
    { FileName: string
      SizeBytes: int64
      Content: string }

type SubmittedFile =
    { StudentId: Guid
      QuizTitle: string
      Score: float
      Attachment: SubmissionAttachment }

type PasswordHash =
    { Salt: byte[]
      Hash: byte[]
      Iterations: int }

type TeacherAccount =
    { Name: string
      Email: string
      Password: PasswordHash }

type StudentAccount =
    { StudentId: Guid
      Password: PasswordHash }

type Enrollment =
    { StudentId: Guid
      CodeHash: string }

[<CLIMutable>]
type SchoolData =
    { [<JsonRequired>] Version: int
      [<JsonRequired>] Teacher: TeacherAccount option
      [<JsonRequired>] StudentAccounts: StudentAccount list
      [<JsonRequired>] Enrollments: Enrollment list
      [<JsonRequired>] Students: StudentRecord list
      MockSubmissionStudentId: Guid option
      [<JsonRequired>] SubmittedFile: SubmittedFile option }

type AppState =
    { Data: SchoolData
      CurrentScreen: Screen
      LoggedInUser: RegisteredUser option
      ActiveModal: ModalState
      OpenMenuStudentId: Guid option
      DirectoryError: string option }

module State =

    let start (data: SchoolData) : AppState =
        { Data = data
          CurrentScreen = if Option.isSome data.Teacher then Login else Registration
          LoggedInUser = None
          ActiveModal = NoModal
          OpenMenuStudentId = None
          DirectoryError = None }

    let initialState =
        start
            { Version = 1
              Teacher = None
              StudentAccounts = []
              Enrollments = []
              Students = Domain.seededStudents
              MockSubmissionStudentId = None
              SubmittedFile = None }

    let private sameEmail (left: string) (right: string) =
        String.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase)

    /// PBKDF2-HMAC-SHA256 (RFC 8018) for a single 32-byte block, computed in F#.
    /// Produces the same bytes as Rfc2898DeriveBytes.Pbkdf2; used only when the OS
    /// crypto provider lacks PBKDF2 (e.g. running under Wine on Linux).
    let private pbkdf2Sha256 (password: string) (salt: byte[]) (iterations: int) : byte[] =
        use hmac = new HMACSHA256(Encoding.UTF8.GetBytes password)
        let first = hmac.ComputeHash(Array.append salt [| 0uy; 0uy; 0uy; 1uy |])

        seq { 2..iterations }
        |> Seq.fold
            (fun (previous: byte[], acc: byte[]) _ ->
                let next = hmac.ComputeHash previous
                next, Array.map2 (^^^) acc next)
            (first, first)
        |> snd

    let private hashPassword (password: string) (salt: byte[]) iterations =
        try
            Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32)
        with :? CryptographicException ->
            pbkdf2Sha256 password salt iterations

    let private createPassword password =
        let salt = RandomNumberGenerator.GetBytes(16)
        let iterations = 600_000

        { Salt = salt
          Hash = hashPassword password salt iterations
          Iterations = iterations }

    let private matchesPassword password (stored: PasswordHash) =
        let actual = hashPassword password stored.Salt stored.Iterations
        CryptographicOperations.FixedTimeEquals(actual.AsSpan(), stored.Hash.AsSpan())

    let private hashCode (code: string) =
        SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant())) |> Convert.ToHexString

    let private requireAdmin (state: AppState) =
        match state.LoggedInUser with
        | Some user when Domain.isAdmin user.Role -> Ok ()
        | _ -> Error "Only teachers can modify student records."

    let findStudentForUser (user: RegisteredUser) (students: StudentRecord list) =
        user.StudentId
        |> Option.bind (fun id -> students |> List.tryFind (fun student -> student.Id = id))

    let private navigate screen (state: AppState) =
        { state with
            CurrentScreen = screen
            ActiveModal = NoModal
            OpenMenuStudentId = None
            DirectoryError = None }

    let logout state = navigate Login { state with LoggedInUser = None }

    let goToRegistration state = navigate Registration { state with LoggedInUser = None }

    let setupTeacher (name: string) (email: string) password (state: AppState) =
        let name = name.Trim()
        let email = email.Trim()

        if Option.isSome state.Data.Teacher then
            Error "A teacher account has already been set up on this installation."
        elif String.IsNullOrWhiteSpace name then
            Error "Please enter your name."
        elif not (Domain.isValidEmail email) then
            Error "Please enter a valid email address."
        elif sameEmail Domain.constantMockSubmission.StudentEmail email
             || (state.Data.Students |> List.exists (fun student -> sameEmail student.Email email)) then
            Error "This email belongs to a student record."
        elif String.IsNullOrWhiteSpace password then
            Error "Please enter a password."
        else
            let teacher = { Name = name; Email = email; Password = createPassword password }
            Ok (logout { state with Data = { state.Data with Teacher = Some teacher } })

    let issueEnrollmentCode studentId (state: AppState) =
        match requireAdmin state with
        | Error message -> Error message
        | Ok () when state.Data.Students |> List.forall (fun student -> student.Id <> studentId) ->
            Error "This student record no longer exists."
        | Ok () when state.Data.StudentAccounts |> List.exists (fun account -> account.StudentId = studentId) ->
            Error "This student already has an account."
        | Ok () ->
            let code = RandomNumberGenerator.GetBytes(16) |> Convert.ToHexString
            let enrollment = { StudentId = studentId; CodeHash = hashCode code }
            let remaining = state.Data.Enrollments |> List.filter (fun entry -> entry.StudentId <> studentId)

            Ok
                { state with
                    Data = { state.Data with Enrollments = enrollment :: remaining }
                    ActiveModal = EnrollmentCodeModal code
                    OpenMenuStudentId = None
                    DirectoryError = None }

    let registerStudent (email: string) code password (state: AppState) =
        if String.IsNullOrWhiteSpace code then
            Error "Enter the enrollment code from your teacher."
        elif String.IsNullOrWhiteSpace password then
            Error "Please enter a password."
        else
            let enrollment =
                let codeHash = hashCode code
                state.Data.Enrollments |> List.tryFind (fun entry -> entry.CodeHash = codeHash)

            let student =
                enrollment
                |> Option.bind (fun entry ->
                    state.Data.Students
                    |> List.tryFind (fun student -> student.Id = entry.StudentId && sameEmail student.Email email))

            match student with
            | None -> Error "The email and enrollment code do not match a student invitation."
            | Some student when state.Data.StudentAccounts |> List.exists (fun account -> account.StudentId = student.Id) ->
                Error "This student already has an account."
            | Some student ->
                let account = { StudentId = student.Id; Password = createPassword password }

                let data =
                    { state.Data with
                        StudentAccounts = account :: state.Data.StudentAccounts
                        Enrollments = state.Data.Enrollments |> List.filter (fun entry -> entry.StudentId <> student.Id) }

                Ok (logout { state with Data = data })

    let loginUser email password (state: AppState) =
        let user =
            match state.Data.Teacher with
            | Some teacher when sameEmail teacher.Email email ->
                if matchesPassword password teacher.Password then
                    Some { Name = teacher.Name; Email = teacher.Email; Role = Admin; StudentId = None }
                else
                    None
            | _ ->
                state.Data.Students
                |> List.tryFind (fun student -> sameEmail student.Email email)
                |> Option.bind (fun student ->
                    state.Data.StudentAccounts
                    |> List.tryFind (fun account -> account.StudentId = student.Id)
                    |> Option.filter (fun account -> matchesPassword password account.Password)
                    |> Option.map (fun _ ->
                        { Name = student.Name; Email = student.Email; Role = Viewer; StudentId = Some student.Id }))

        match user with
        | Some user -> Ok (navigate Home { state with LoggedInUser = Some user })
        | None -> Error "Invalid email or password."

    let private validateStudent studentId name email grade (data: SchoolData) =
        if String.IsNullOrWhiteSpace name then
            Error "Student name is required."
        elif not (Domain.isValidEmail email) then
            Error "Please enter a valid student email."
        elif not (Domain.isValidGrade grade) then
            Error "Grade must be between 1 and 12."
        elif data.Teacher |> Option.exists (fun teacher -> sameEmail teacher.Email email) then
            Error "This email belongs to the teacher account."
        elif data.Students |> List.exists (fun student -> Some student.Id <> studentId && sameEmail student.Email email) then
            Error "Another student already uses this email."
        else
            Ok ()

    let addStudent (name: string) (email: string) grade (state: AppState) =
        let name = name.Trim()
        let email = email.Trim()

        requireAdmin state
        |> Result.bind (fun () -> validateStudent None name email grade state.Data)
        |> Result.map (fun () ->
            let student =
                { Id = Guid.NewGuid()
                  Name = name
                  Email = email
                  Grade = grade
                  Exams = Domain.generateDummyExams email }

            navigate Home { state with Data = { state.Data with Students = state.Data.Students @ [ student ] } })

    let updateStudent studentId (name: string) (email: string) grade (state: AppState) =
        let name = name.Trim()
        let email = email.Trim()

        requireAdmin state
        |> Result.bind (fun () ->
            match state.Data.Students |> List.tryFind (fun student -> student.Id = studentId) with
            | None -> Error "This student record no longer exists."
            | Some previous ->
                validateStudent (Some studentId) name email grade state.Data
                |> Result.map (fun () ->
                    let students =
                        state.Data.Students
                        |> List.map (fun student ->
                            if student.Id = studentId then
                                { student with Name = name; Email = email; Grade = grade }
                            else
                                student)

                    let enrollments =
                        if sameEmail previous.Email email then state.Data.Enrollments
                        else state.Data.Enrollments |> List.filter (fun entry -> entry.StudentId <> studentId)

                    navigate Home { state with Data = { state.Data with Students = students; Enrollments = enrollments } }))

    let deleteStudent studentId (state: AppState) =
        match requireAdmin state with
        | Error message -> Error message
        | Ok () when state.Data.Students |> List.forall (fun student -> student.Id <> studentId) ->
            Error "This student record no longer exists."
        | Ok () ->
            let data =
                { state.Data with
                    Students = state.Data.Students |> List.filter (fun student -> student.Id <> studentId)
                    StudentAccounts = state.Data.StudentAccounts |> List.filter (fun account -> account.StudentId <> studentId)
                    Enrollments = state.Data.Enrollments |> List.filter (fun entry -> entry.StudentId <> studentId)
                    MockSubmissionStudentId = state.Data.MockSubmissionStudentId |> Option.filter ((<>) studentId)
                    SubmittedFile = state.Data.SubmittedFile |> Option.filter (fun file -> file.StudentId <> studentId) }

            Ok (navigate Home { state with Data = data })

    let private examWithScore score (exam: ExamRecord) =
        { exam with Grade = score; QuizStatus = score >= Domain.passingGradeThreshold }

    let private sameExam title date (exam: ExamRecord) =
        let parseDate (text: string) = DateOnly.TryParseExact(text, "d/M/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None)
        let sameDate () =
            match parseDate date, parseDate exam.QuizDate with
            | (true, left), (true, right) -> left = right
            | _ -> false

        String.Equals(title, exam.QuizTitle, StringComparison.OrdinalIgnoreCase)
        && (date = exam.QuizDate || sameDate ())

    let private findStudentForGradeChange studentId (state: AppState) =
        requireAdmin state
        |> Result.bind (fun () ->
            match state.Data.Students |> List.tryFind (fun student -> student.Id = studentId) with
            | Some student -> Ok student
            | None -> Error "This student record no longer exists.")

    let private mockStudentId (data: SchoolData) =
        data.MockSubmissionStudentId |> Option.orElseWith (fun () -> data.SubmittedFile |> Option.map (fun file -> file.StudentId))

    let private saveExams studentId exams submittedFile (state: AppState) =
        let data =
            { state.Data with
                Students = state.Data.Students |> List.map (fun student ->
                    if student.Id = studentId then { student with Exams = exams } else student)
                MockSubmissionStudentId = mockStudentId state.Data
                SubmittedFile = submittedFile }

        navigate Home { state with Data = data }

    let addExam studentId (title: string) (date: DateOnly) score (state: AppState) =
        findStudentForGradeChange studentId state
        |> Result.bind (fun student ->
            let title = title.Trim()
            let date = date.ToString("d/M/yyyy", CultureInfo.InvariantCulture)

            if String.IsNullOrWhiteSpace title then
                Error "Enter an exam title."
            elif not (Domain.isValidScore score) then
                Error "Enter a score between 0 and 100."
            elif student.Exams |> List.exists (sameExam title date) then
                Error "This student already has an exam with this title and date."
            else
                let exam = { QuizTitle = title; QuizDate = date; Grade = score; QuizStatus = score >= Domain.passingGradeThreshold }
                Ok (saveExams studentId (student.Exams @ [ exam ]) state.Data.SubmittedFile state))

    let private changeExam studentId index change (state: AppState) =
        findStudentForGradeChange studentId state
        |> Result.bind (fun student ->
            match List.tryItem index student.Exams with
            | None -> Error "This exam record no longer exists."
            | Some exam ->
                change exam
                |> Result.map (fun replacement ->
                    let exams =
                        match replacement with
                        | Some exam -> List.updateAt index exam student.Exams
                        | None -> List.removeAt index student.Exams

                    let submittedFile =
                        let sample = Domain.constantMockSubmission
                        match state.Data.SubmittedFile with
                        | Some file when file.StudentId = studentId && sameExam sample.QuizTitle sample.QuizDate exam ->
                            replacement |> Option.map (fun revised -> { file with Score = revised.Grade })
                        | file -> file

                    saveExams studentId exams submittedFile state))

    let updateExamScore studentId index score (state: AppState) =
        changeExam studentId index (fun exam ->
            if Domain.isValidScore score then Ok (Some (examWithScore score exam))
            else Error "Enter a score between 0 and 100.") state

    let deleteExam studentId index (state: AppState) =
        changeExam studentId index (fun _ -> Ok None) state

    let submitMockGrade score attachment (state: AppState) =
        requireAdmin state
        |> Result.bind (fun () ->
            if not (Domain.isValidScore score) then
                Error "Please enter a valid numeric grade between 0 and 100."
            else
                let submission = Domain.constantMockSubmission
                let existingStudent =
                    mockStudentId state.Data
                    |> Option.bind (fun id -> state.Data.Students |> List.tryFind (fun student -> student.Id = id))
                    |> Option.orElseWith (fun () ->
                        state.Data.Students |> List.tryFind (fun student -> sameEmail student.Email submission.StudentEmail))

                let exam =
                    { QuizDate = submission.QuizDate
                      QuizTitle = submission.QuizTitle
                      Grade = score
                      QuizStatus = score >= Domain.passingGradeThreshold }

                let student, students =
                    match existingStudent with
                    | Some student ->
                        let others =
                            student.Exams
                            |> List.filter (sameExam exam.QuizTitle exam.QuizDate >> not)

                        let updated = { student with Exams = others @ [ exam ] }
                        updated, state.Data.Students |> List.map (fun current -> if current.Id = updated.Id then updated else current)
                    | None ->
                        let student =
                            { Id = Guid.NewGuid()
                              Name = submission.StudentName
                              Email = submission.StudentEmail
                              Grade = submission.Grade
                              Exams = [ exam ] }

                        student, state.Data.Students @ [ student ]

                let file = { StudentId = student.Id; QuizTitle = exam.QuizTitle; Score = score; Attachment = attachment }
                let data = { state.Data with Students = students; MockSubmissionStudentId = Some student.Id; SubmittedFile = Some file }
                Ok (navigate Home { state with Data = data }))
