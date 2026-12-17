namespace StudentGradesApp

open System
open System.Globalization
open System.Net.Mail

/// Application authorization role.
/// Teacher maps to Admin; Student maps to Viewer.
type Role =
    | Admin
    | Viewer

/// Single quiz/exam entry belonging to a student.
type ExamRecord =
    { QuizDate: string
      QuizTitle: string
      Grade: float
      QuizStatus: bool }

/// Student record containing profile details and exam history.
type StudentRecord =
    { Id: Guid
      Name: string
      Email: string
      Grade: int
      Exams: ExamRecord list }

type ClassStatistics =
    { ExamCount: int
      Average: float
      PassRate: float
      FailRate: float
      HighestGrade: StudentRecord * ExamRecord
      LowestGrade: StudentRecord * ExamRecord }

/// Aggregate results for one exam title across every student who took it.
type ExamSummary =
    { Title: string
      Attempts: int
      Mean: float
      PassPercent: float
      Highest: float
      Lowest: float }

/// Direction of a student's scores across their exams, in date order.
type Trend =
    | Improving
    | Declining
    | Steady
    | NotEnoughData

/// Account information for the current sign-in session.
type RegisteredUser =
    { Name: string
      Email: string
      Role: Role
      StudentId: Guid option }

/// Constant mock exam submission payload for teacher grading.
type MockSubmissionData =
    { StudentName: string
      StudentEmail: string
      Grade: int
      QuizTitle: string
      QuizDate: string }

/// Overall student standing derived from pass rate across exams.
type StudentStatus =
    | Good
    | Failing

/// Top-level navigation screen.
type Screen =
    | Registration
    | Login
    | Home

module Domain =

    let passingGradeThreshold = 50.0

    let roleDisplayName (role: Role) : string =
        match role with
        | Admin -> "Teacher (Admin)"
        | Viewer -> "Student (Viewer)"

    let roleShortName (role: Role) : string =
        match role with
        | Admin -> "Admin"
        | Viewer -> "Viewer"

    let isAdmin (role: Role) : bool =
        match role with
        | Admin -> true
        | Viewer -> false

    let isViewer (role: Role) : bool =
        not (isAdmin role)

    /// Computes average grade across a student's exams (0.0 when no exams exist).
    let calculateAverage (exams: ExamRecord list) : float =
        match exams with
        | [] -> 0.0
        | xs -> xs |> List.averageBy (fun exam -> exam.Grade)

    /// Computes percentage (0..100) of passed exams.
    let passPercentage (exams: ExamRecord list) : float =
        match exams with
        | [] -> 0.0
        | xs ->
            let passedCount = xs |> List.filter (fun exam -> exam.QuizStatus) |> List.length
            (float passedCount / float xs.Length) * 100.0

    /// Returns Good only if strictly more than 50% of exams have QuizStatus = true; otherwise Failing.
    let calculateStatistics (exams: ExamRecord list) : StudentStatus =
        if passPercentage exams > 50.0 then Good else Failing

    let statusText (status: StudentStatus) : string =
        match status with
        | Good -> "Good"
        | Failing -> "Failing"

    let examStatusText (passed: bool) : string =
        if passed then "Pass" else "Fail"

    let isValidEmail (email: string) : bool =
        let trimmed = email.Trim()
        match MailAddress.TryCreate(trimmed) with
        | true, address ->
            address.Address = trimmed
            && address.Host.IndexOf('.') > 0
            && not (address.Host.EndsWith('.'))
            && not (Seq.exists Char.IsWhiteSpace trimmed)
        | false, _ -> false

    let isValidGrade (grade: int) : bool =
        grade >= 1 && grade <= 12

    let isValidScore (score: float) : bool =
        not (Double.IsNaN score) && not (Double.IsInfinity score) && score >= 0.0 && score <= 100.0

    /// Generates a varied set of dummy exams for newly created students.
    let generateDummyExams (seedText: string) : ExamRecord list =
        let hash =
            seedText.Trim().ToLowerInvariant()
            |> Seq.fold (fun acc ch -> (acc * 31 + int ch) &&& 0x7FFFFFFF) 17

        let score1 = float (45 + (hash % 51))
        let score2 = float (35 + ((hash / 7) % 61))
        let score3 = float (50 + ((hash / 13) % 48))

        [ { QuizDate = "05/10/2026"
            QuizTitle = "Quiz 1: Foundations"
            Grade = score1
            QuizStatus = score1 >= passingGradeThreshold }
          { QuizDate = "19/10/2026"
            QuizTitle = "Quiz 2: Applied Practice"
            Grade = score2
            QuizStatus = score2 >= passingGradeThreshold }
          { QuizDate = "02/11/2026"
            QuizTitle = "Midterm Evaluation"
            Grade = score3
            QuizStatus = score3 >= passingGradeThreshold } ]

    /// Each recorded exam counts once, including when students have different numbers of exams.
    let calculateClassStatistics (students: StudentRecord list) : ClassStatistics option =
        let grades = students |> List.collect (fun student -> student.Exams |> List.map (fun exam -> student, exam))

        match grades with
        | [] -> None
        | _ ->
            let exams = grades |> List.map snd
            let passRate = passPercentage exams
            let score (_, exam: ExamRecord) = exam.Grade

            Some
                { ExamCount = exams.Length
                  Average = calculateAverage exams
                  PassRate = passRate
                  FailRate = 100.0 - passRate
                  HighestGrade = grades |> List.maxBy score
                  LowestGrade = grades |> List.minBy score }

    // ---------------------------------------------------------------
    // Reports and analytics. Every function below is pure: it takes
    // student data and returns a new value, with no side effects.
    // ---------------------------------------------------------------

    /// Active pattern that classifies a score into a letter-grade band.
    let (|A|B|C|D|F|) score =
        if score >= 90.0 then A elif score >= 80.0 then B
        elif score >= 70.0 then C elif score >= 50.0 then D else F

    let letterGrade (score: float) : string =
        match score with
        | A -> "A"
        | B -> "B"
        | C -> "C"
        | D -> "D"
        | F -> "F"

    /// Every exam score in the class, flattened from all students.
    let allScores (students: StudentRecord list) : float list =
        students |> List.collect (fun s -> s.Exams |> List.map (fun e -> e.Grade))

    /// Number of exams in each letter band, A to F. Bands with no exams are listed with 0.
    let gradeDistribution (students: StudentRecord list) : (string * int) list =
        let counts =
            students
            |> List.collect (fun s -> s.Exams)
            |> List.countBy (fun e -> letterGrade e.Grade)
            |> Map.ofList

        [ "A"; "B"; "C"; "D"; "F" ]
        |> List.map (fun letter -> letter, counts |> Map.tryFind letter |> Option.defaultValue 0)

    /// Middle value of the sorted scores (average of the two middle values for an even count).
    let median (values: float list) : float option =
        match List.sort values with
        | [] -> None
        | sorted ->
            let count = sorted.Length
            let middle = count / 2
            if count % 2 = 1 then Some sorted[middle]
            else Some((sorted[middle - 1] + sorted[middle]) / 2.0)

    /// Population standard deviation: how far scores typically sit from the mean.
    let standardDeviation (values: float list) : float option =
        match values with
        | [] -> None
        | _ ->
            let mean = List.average values
            values |> List.averageBy (fun v -> (v - mean) ** 2.0) |> sqrt |> Some

    /// One summary per exam title (case-insensitive), hardest exam (lowest mean) first.
    let examSummaries (students: StudentRecord list) : ExamSummary list =
        students
        |> List.collect (fun s -> s.Exams)
        |> List.groupBy (fun e -> e.QuizTitle.Trim().ToLowerInvariant())
        |> List.map (fun (_, exams) ->
            let scores = exams |> List.map (fun e -> e.Grade)
            { Title = (List.head exams).QuizTitle.Trim()
              Attempts = exams.Length
              Mean = calculateAverage exams
              PassPercent = passPercentage exams
              Highest = List.max scores
              Lowest = List.min scores })
        |> List.sortBy (fun summary -> summary.Mean)

    /// Students with at least one exam, paired with their average, best first.
    let rankStudents (students: StudentRecord list) : (StudentRecord * float) list =
        students
        |> List.filter (fun s -> not s.Exams.IsEmpty)
        |> List.map (fun s -> s, calculateAverage s.Exams)
        |> List.sortByDescending snd

    let topStudents count = rankStudents >> List.truncate count

    let bottomStudents count = rankStudents >> List.rev >> List.truncate count

    let private examDate (exam: ExamRecord) =
        match DateOnly.TryParseExact(exam.QuizDate.Trim(), "d/M/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None) with
        | true, date -> Some date
        | false, _ -> None

    /// Average change in score between consecutive exams, in date order.
    let averageChange (exams: ExamRecord list) : float option =
        match exams |> List.sortBy examDate |> List.pairwise with
        | [] -> None
        | pairs -> pairs |> List.averageBy (fun (earlier, later) -> later.Grade - earlier.Grade) |> Some

    /// Improving or Declining when scores move by more than 2 points per exam on average.
    let studentTrend (exams: ExamRecord list) : Trend =
        match averageChange exams with
        | None -> NotEnoughData
        | Some change when change > 2.0 -> Improving
        | Some change when change < -2.0 -> Declining
        | Some _ -> Steady

    let trendText (trend: Trend) : string =
        match trend with
        | Improving -> "Improving"
        | Declining -> "Declining"
        | Steady -> "Steady"
        | NotEnoughData -> "Not enough exams"

    /// Sample records for a new installation.
    let seededStudents: StudentRecord list =
        [ { Id = Guid.Parse("11111111-1111-1111-1111-111111111111")
            Name = "Ali"
            Email = "one@gmail.com"
            Grade = 11
            Exams =
              [ { QuizDate = "25/7/2026"
                  QuizTitle = "chapter 1 quiz"
                  Grade = 25.0
                  QuizStatus = false } ] }
          { Id = Guid.Parse("22222222-2222-2222-2222-222222222222")
            Name = "Layla Hassan"
            Email = "layla.hassan@school.edu"
            Grade = 12
            Exams =
              [ { QuizDate = "10/8/2026"
                  QuizTitle = "Algorithms Basics"
                  Grade = 88.0
                  QuizStatus = true }
                { QuizDate = "18/9/2026"
                  QuizTitle = "Data Structures Quiz"
                  Grade = 92.0
                  QuizStatus = true } ] }
          { Id = Guid.Parse("33333333-3333-3333-3333-333333333333")
            Name = "Omar Khaled"
            Email = "omar.khaled@school.edu"
            Grade = 10
            Exams =
              [ { QuizDate = "02/9/2026"
                  QuizTitle = "Functions & Recursion"
                  Grade = 75.0
                  QuizStatus = true }
                { QuizDate = "15/9/2026"
                  QuizTitle = "Pattern Matching"
                  Grade = 60.0
                  QuizStatus = true }
                { QuizDate = "01/10/2026"
                  QuizTitle = "Higher-Order Functions"
                  Grade = 40.0
                  QuizStatus = false } ] }
          { Id = Guid.Parse("44444444-4444-4444-4444-444444444444")
            Name = "Nour Tarek"
            Email = "nour.tarek@school.edu"
            Grade = 9
            Exams =
              [ { QuizDate = "12/9/2026"
                  QuizTitle = "Intro to Types"
                  Grade = 55.0
                  QuizStatus = true }
                { QuizDate = "28/9/2026"
                  QuizTitle = "Lists and Records"
                  Grade = 35.0
                  QuizStatus = false } ] } ]

    /// Constant mock student submission displayed to teachers for grading.
    let constantMockSubmission: MockSubmissionData =
        { StudentName = "Sara Mahmoud"
          StudentEmail = "sara.mahmoud@school.edu"
          Grade = 11
          QuizTitle = "Chapter 2 Essay: Immutable Data Modeling"
          QuizDate = "25/11/2026" }
