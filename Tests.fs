namespace StudentGradesApp

open System
open System.IO
open System.Text.Json.Nodes

module Tests =

    let private assertTrue (label: string) (condition: bool) =
        if not condition then
            failwithf "Assertion failed: %s" label

    let private assertEqual (label: string) (expected: 'T) (actual: 'T) =
        if expected <> actual then
            failwithf "Assertion failed (%s): expected %A, got %A" label expected actual

    let private get result = Result.defaultWith failwith result

    let private enrollmentCode (state: AppState) =
        match state.ActiveModal with
        | EnrollmentCodeModal code -> code
        | _ -> failwith "Expected an enrollment code."

    let private verifyPersistence (data: SchoolData) =
        let directory = Path.Combine(Path.GetTempPath(), "student-grades-tests-" + Guid.NewGuid().ToString("N"))
        try
            do
                let fileLock, initial = Storage.openStore directory |> get
                use fileLock = fileLock
                assertEqual "First launch shows teacher setup" Registration initial.CurrentScreen
                assertTrue "A second store writer is rejected" (Storage.openStore directory |> Result.isError)
                Storage.save directory data |> get

            do
                let fileLock, restored = Storage.openStore directory |> get
                use fileLock = fileLock
                assertEqual "Saved data round-trips" data restored.Data
                assertEqual "Restart requires sign-in" Login restored.CurrentScreen
                assertEqual "No saved session" None restored.LoggedInUser

            let path = Path.Combine(directory, "school.json")
            let saved = File.ReadAllText path
            assertTrue "Teacher password is absent from disk" (not (saved.Contains("admin123")))
            assertTrue "Student password is absent from disk" (not (saved.Contains("student-secret")))

            let legacy = JsonNode.Parse(saved).AsObject()
            assertTrue "Current save includes the mock student link" (legacy.Remove("MockSubmissionStudentId"))
            File.WriteAllText(path, legacy.ToJsonString())
            do
                let fileLock, restored = Storage.openStore directory |> get
                use fileLock = fileLock
                assertEqual "Older saves without the mock student link still load"
                    { data with MockSubmissionStudentId = None } restored.Data

            File.WriteAllText(path, "{}")
            assertTrue "An incomplete data file is rejected" (Storage.openStore directory |> Result.isError)
        finally
            if Directory.Exists directory then
                Directory.Delete(directory, true)

    let runAll () =
        // 1. Seeded Ali record matches specification
        let aliOpt =
            Domain.seededStudents
            |> List.tryFind (fun s -> s.Email = "one@gmail.com")

        assertTrue "Seeded student Ali exists" (Option.isSome aliOpt)
        let ali = aliOpt.Value
        assertEqual "Ali name" "Ali" ali.Name
        assertEqual "Ali grade" 11 ali.Grade
        assertEqual "Ali exam count" 1 ali.Exams.Length
        assertEqual "Ali exam date" "25/7/2026" ali.Exams.Head.QuizDate
        assertEqual "Ali exam title" "chapter 1 quiz" ali.Exams.Head.QuizTitle
        assertEqual "Ali exam grade" 25.0 ali.Exams.Head.Grade
        assertEqual "Ali exam status" false ali.Exams.Head.QuizStatus
        assertEqual "Ali average" 25.0 (Domain.calculateAverage ali.Exams)
        assertEqual "Ali statistics" Failing (Domain.calculateStatistics ali.Exams)

        // 2. Statistics boundary (> 50% true -> Good; <= 50% -> Failing)
        let halfPass =
            [ { QuizDate = "1/1/2026"; QuizTitle = "Q1"; Grade = 80.0; QuizStatus = true }
              { QuizDate = "2/1/2026"; QuizTitle = "Q2"; Grade = 30.0; QuizStatus = false } ]
        assertEqual "Exactly 50% pass is Failing" Failing (Domain.calculateStatistics halfPass)

        let overHalfPass =
            halfPass
            @ [ { QuizDate = "3/1/2026"; QuizTitle = "Q3"; Grade = 70.0; QuizStatus = true } ]
        assertEqual "66.7% pass is Good" Good (Domain.calculateStatistics overHalfPass)

        let classStats = Domain.calculateClassStatistics Domain.seededStudents |> Option.get
        let highestStudent, highestExam = classStats.HighestGrade
        let lowestStudent, lowestExam = classStats.LowestGrade
        assertEqual "Class counts all eight exams" 8 classStats.ExamCount
        assertEqual "Class average weights every exam equally" 58.75 classStats.Average
        assertEqual "Class pass rate is based on exams" 62.5 classStats.PassRate
        assertEqual "Class fail rate is based on exams" 37.5 classStats.FailRate
        assertEqual "Class high identifies the exact exam" ("Layla Hassan", "Data Structures Quiz", 92.0)
            (highestStudent.Name, highestExam.QuizTitle, highestExam.Grade)
        assertEqual "Class low identifies the exact exam" ("Ali", "chapter 1 quiz", 25.0)
            (lowestStudent.Name, lowestExam.QuizTitle, lowestExam.Grade)
        assertEqual "A class without exam grades has no statistics" None
            (Domain.calculateClassStatistics [ { ali with Exams = [] } ])

        let standout = { ali with Exams = [ { ali.Exams.Head with Grade = 100.0; QuizStatus = true }; ali.Exams.Head ] }
        let layla = Domain.seededStudents[1]
        let topStudent, topExam = (Domain.calculateClassStatistics [ standout; layla ] |> Option.get).HighestGrade
        assertTrue "The top exam can belong to a student with a lower average"
            (Domain.calculateAverage standout.Exams < Domain.calculateAverage layla.Exams)
        assertEqual "The highest individual grade wins" (ali.Id, 100.0) (topStudent.Id, topExam.Grade)

        // Reports and analytics (seeded scores: 25 35 40 55 60 75 88 92)
        let seeded = Domain.seededStudents
        let scores = Domain.allScores seeded
        assertEqual "Letter bands follow the active pattern" [ "A"; "B"; "C"; "D"; "F" ]
            ([ 90.0; 89.9; 70.0; 50.0; 49.9 ] |> List.map Domain.letterGrade)
        assertEqual "Grade distribution lists every band in order" [ "A", 1; "B", 1; "C", 1; "D", 2; "F", 3 ]
            (Domain.gradeDistribution seeded)
        assertEqual "Empty bands are reported as zero" [ "A", 0; "B", 0; "C", 0; "D", 0; "F", 1 ]
            (Domain.gradeDistribution [ ali ])
        assertEqual "Median of an even count averages the middle pair" (Some 57.5) (Domain.median scores)
        assertEqual "Median of an odd count is the middle value" (Some 40.0) (Domain.median [ 75.0; 40.0; 25.0 ])
        assertEqual "Median of no scores is None" None (Domain.median [])
        let deviation = Domain.standardDeviation scores |> Option.get
        assertTrue "Standard deviation matches sqrt(536.9375)" (abs (deviation - sqrt 536.9375) < 1e-9)
        assertEqual "Identical scores have zero deviation" (Some 0.0) (Domain.standardDeviation [ 70.0; 70.0 ])
        assertEqual "Standard deviation of no scores is None" None (Domain.standardDeviation [])

        let summaries = Domain.examSummaries seeded
        assertEqual "One summary per distinct exam title" 8 summaries.Length
        assertEqual "Hardest exam is listed first" ("chapter 1 quiz", 25.0) (summaries.Head.Title, summaries.Head.Mean)
        let sharedExam = { ali with Id = Guid.NewGuid(); Exams = [ { ali.Exams.Head with QuizTitle = " Chapter 1 Quiz "; Grade = 75.0; QuizStatus = true } ] }
        let grouped = Domain.examSummaries [ ali; sharedExam ] |> List.exactlyOne
        assertEqual "Exam titles are grouped ignoring case and spaces" (2, 50.0, 50.0, 75.0, 25.0)
            (grouped.Attempts, grouped.Mean, grouped.PassPercent, grouped.Highest, grouped.Lowest)

        assertEqual "Top student by average" [ "Layla Hassan", 90.0 ]
            (Domain.topStudents 1 seeded |> List.map (fun (s, avg) -> s.Name, avg))
        assertEqual "Bottom two students by average, lowest first" [ "Ali"; "Nour Tarek" ]
            (Domain.bottomStudents 2 seeded |> List.map (fun (s, _) -> s.Name))
        assertTrue "Students without exams are not ranked"
            (Domain.rankStudents [ { ali with Exams = [] } ] |> List.isEmpty)

        let trendOf name = seeded |> List.find (fun s -> s.Name = name) |> fun s -> Domain.studentTrend s.Exams
        assertEqual "Rising scores are Improving" Improving (trendOf "Layla Hassan")
        assertEqual "Falling scores are Declining" Declining (trendOf "Omar Khaled")
        assertEqual "One exam is not enough for a trend" NotEnoughData (trendOf "Ali")
        assertEqual "Small changes are Steady" Steady
            (Domain.studentTrend [ { ali.Exams.Head with Grade = 60.0 }; { ali.Exams.Head with QuizDate = "1/8/2026"; Grade = 61.0 } ])
        let outOfOrder =
            [ { ali.Exams.Head with QuizDate = "1/9/2026"; Grade = 90.0 }
              { ali.Exams.Head with QuizDate = "1/8/2026"; Grade = 50.0 } ]
        assertEqual "Trend uses exam dates, not list order" Improving (Domain.studentTrend outOfOrder)

        let initial = State.initialState
        let configured = State.setupTeacher "Ms. Huda" "huda@school.edu" "admin123" initial |> get
        assertTrue "Teacher setup is available only once"
            (State.setupTeacher "Other Teacher" "other@school.edu" "other-secret" configured |> Result.isError)

        let adminHome = State.loginUser "huda@school.edu" "admin123" configured |> get
        assertEqual "Teacher signs in as Admin" (Some Admin) (adminHome.LoggedInUser |> Option.map (fun user -> user.Role))
        assertTrue "An email alone cannot claim an existing student"
            (State.registerStudent ali.Email "wrong-code" "student-secret" configured |> Result.isError)

        let oldInvitation = State.issueEnrollmentCode ali.Id adminHome |> get
        let invitation = State.issueEnrollmentCode ali.Id oldInvitation |> get
        let code = enrollmentCode invitation
        assertTrue "Reissuing a code invalidates the old one"
            (State.registerStudent ali.Email (enrollmentCode oldInvitation) "student-secret" invitation |> Result.isError)
        assertTrue "A code is tied to its own student email"
            (State.registerStudent "someone@example.test" code "student-secret" invitation |> Result.isError)

        let enrolled = State.registerStudent ali.Email code "student-secret" (State.goToRegistration invitation) |> get
        assertTrue "Enrollment codes can only be used once"
            (State.registerStudent ali.Email code "another-pass" enrolled |> Result.isError)
        assertTrue "Wrong password rejected" (State.loginUser ali.Email "wrong" enrolled |> Result.isError)

        let studentHome = State.loginUser (ali.Email.ToUpperInvariant()) "student-secret" enrolled |> get
        assertEqual "Student signs in as Viewer" (Some Viewer) (studentHome.LoggedInUser |> Option.map (fun user -> user.Role))
        assertEqual "Navigates to Home" Home studentHome.CurrentScreen
        assertEqual "Only the linked student record is used for the profile"
            (Some ali) (State.findStudentForUser studentHome.LoggedInUser.Value studentHome.Data.Students)

        let file = { FileName = "essay.txt"; SizeBytes = 4L; Content = "demo" }
        assertTrue "Viewer cannot add student" (State.addStudent "Test" "t@test.com" 5 studentHome |> Result.isError)
        assertTrue "Viewer cannot edit student" (State.updateStudent ali.Id ali.Name ali.Email ali.Grade studentHome |> Result.isError)
        assertTrue "Viewer cannot delete student" (State.deleteStudent ali.Id studentHome |> Result.isError)
        assertTrue "Viewer cannot submit mock grade" (State.submitMockGrade 80.0 file studentHome |> Result.isError)
        let examDate = DateOnly(2026, 7, 25)
        assertTrue "Viewer cannot add exam grades" (State.addExam ali.Id "Q2" examDate 80.0 studentHome |> Result.isError)
        assertTrue "Viewer cannot edit exam grades" (State.updateExamScore ali.Id 0 80.0 studentHome |> Result.isError)
        assertTrue "Viewer cannot delete exam grades" (State.deleteExam ali.Id 0 studentHome |> Result.isError)
        assertTrue "Viewer cannot issue enrollment codes" (State.issueEnrollmentCode ali.Id studentHome |> Result.isError)

        let sAdminHome = State.loginUser "huda@school.edu" "admin123" (State.logout studentHome) |> get
        assertTrue "Teacher remains available after student enrollment" sAdminHome.LoggedInUser.IsSome
        assertTrue "Grade 13 rejected" (State.addStudent "Test" "t@test.com" 13 sAdminHome |> Result.isError)
        assertTrue "A malformed email is rejected" (State.addStudent "Test" "t@@test.com" 5 sAdminHome |> Result.isError)
        assertTrue "Missing student edit fails"
            (State.updateStudent Guid.Empty "Missing" "missing@example.test" 5 sAdminHome |> Result.isError)
        assertTrue "Missing student deletion fails" (State.deleteStudent Guid.Empty sAdminHome |> Result.isError)

        assertTrue "Missing exam cannot be edited" (State.updateExamScore ali.Id 1 70.0 sAdminHome |> Result.isError)
        assertTrue "Negative exam index is rejected" (State.deleteExam ali.Id -1 sAdminHome |> Result.isError)
        assertTrue "Missing student cannot receive an exam" (State.addExam Guid.Empty "Q2" examDate 100.0 sAdminHome |> Result.isError)
        assertTrue "Duplicate exam title and date are rejected" (State.addExam ali.Id " CHAPTER 1 QUIZ " examDate 70.0 sAdminHome |> Result.isError)
        assertTrue "Duplicate detection recognizes padded legacy dates"
            (State.addExam Domain.seededStudents[2].Id "functions & recursion" (DateOnly(2026, 9, 2)) 70.0 sAdminHome |> Result.isError)
        assertTrue "A blank exam title is rejected" (State.addExam ali.Id " " examDate 70.0 sAdminHome |> Result.isError)
        for invalidScore in [ -1.0; 100.01; Double.NaN; Double.PositiveInfinity ] do
            assertTrue "An invalid exam score is rejected" (State.updateExamScore ali.Id 0 invalidScore sAdminHome |> Result.isError)

        let addedExam = State.addExam ali.Id " Q2 " examDate 100.0 sAdminHome |> get
        let updatedExam = State.updateExamScore ali.Id 0 50.0 addedExam |> get
        let editedAli = updatedExam.Data.Students |> List.find (fun student -> student.Id = ali.Id)
        assertEqual "Existing exam keeps its title and date" (ali.Exams.Head.QuizTitle, ali.Exams.Head.QuizDate)
            (editedAli.Exams[0].QuizTitle, editedAli.Exams[0].QuizDate)
        assertEqual "Editing updates both the score and the passing flag" (50.0, true) (editedAli.Exams[0].Grade, editedAli.Exams[0].QuizStatus)
        assertEqual "Added exam keeps its title and score" ("Q2", 100.0) (editedAli.Exams[1].QuizTitle, editedAli.Exams[1].Grade)
        let removedExam = State.deleteExam ali.Id 1 updatedExam |> get
        let updatedStats = Domain.calculateClassStatistics removedExam.Data.Students |> Option.get
        assertEqual "Deleting an exam updates the class count" 8 updatedStats.ExamCount
        assertEqual "Changing a failing exam to a pass updates the class rate" 75.0 updatedStats.PassRate
        let emptyStudent = State.deleteExam ali.Id 0 removedExam |> get
        assertEqual "The last exam can be removed" []
            ((emptyStudent.Data.Students |> List.find (fun student -> student.Id = ali.Id)).Exams)

        // Add student (also generates dummy exams)
        let addedRes = State.addStudent "Zaid Rami" "zaid@school.edu" 8 sAdminHome
        assertTrue "Admin can add student" (Result.isOk addedRes)
        let sAdded = Result.defaultWith (fun e -> failwith e) addedRes
        assertEqual "Student count increased" (sAdminHome.Data.Students.Length + 1) sAdded.Data.Students.Length

        // Verify dummy exams generated for newly added student
        let zaid = sAdded.Data.Students |> List.find (fun s -> s.Email = "zaid@school.edu")
        assertTrue "New student has dummy exams" (not zaid.Exams.IsEmpty)
        assertEqual "New student dummy exam count" 3 zaid.Exams.Length

        // Edit student
        let editedRes = State.updateStudent zaid.Id "Zaid Updated" "zaid.updated@school.edu" 9 sAdded
        assertTrue "Admin can edit student" (Result.isOk editedRes)
        let sEdited = Result.defaultWith (fun e -> failwith e) editedRes
        let zaidAfter = sEdited.Data.Students |> List.find (fun s -> s.Id = zaid.Id)
        assertEqual "Edited name persisted" "Zaid Updated" zaidAfter.Name
        assertEqual "Edited grade persisted" 9 zaidAfter.Grade

        let sMoved = State.updateStudent ali.Id "Ali Updated" "ali-updated@example.test" 12 sEdited |> get
        assertTrue "An updated email replaces the old sign-in name"
            (State.loginUser ali.Email "student-secret" sMoved |> Result.isError)

        let updatedViewer = State.loginUser "ali-updated@example.test" "student-secret" sMoved |> get
        let updatedAli = State.findStudentForUser updatedViewer.LoggedInUser.Value updatedViewer.Data.Students |> Option.get
        assertEqual "Email update keeps the original student ID" ali.Id updatedAli.Id
        assertEqual "Email update keeps original quiz history" ali.Exams updatedAli.Exams
        assertEqual "Teacher name and grade edits appear in the linked record" ("Ali Updated", 12) (updatedAli.Name, updatedAli.Grade)

        let mockRes = State.submitMockGrade 88.0 file sMoved
        assertTrue "Admin can submit mock grade" (Result.isOk mockRes)
        let sMocked = get mockRes
        let mockStudent =
            sMocked.Data.Students
            |> List.find (fun s -> s.Email = Domain.constantMockSubmission.StudentEmail)
        assertEqual "Mock student exam recorded" 1 mockStudent.Exams.Length
        assertEqual "Mock student exam pass status" true mockStudent.Exams.Head.QuizStatus
        assertEqual "Mock student stats Good" Good (Domain.calculateStatistics mockStudent.Exams)

        let renamed = State.updateStudent mockStudent.Id "Sara Updated" "sara-updated@example.test" 11 sMocked |> get
        let revisedFile = { file with FileName = "revised-essay.txt" }
        let regraded = State.submitMockGrade 30.0 revisedFile renamed |> get
        let revised = regraded.Data.Students |> List.find (fun student -> student.Id = mockStudent.Id)
        assertEqual "A regrade keeps the same student after editing their email" renamed.Data.Students.Length regraded.Data.Students.Length
        assertEqual "A regrade replaces the original result" [ 30.0 ] (revised.Exams |> List.map (fun exam -> exam.Grade))
        assertEqual "The saved attachment matches the revised grade" (Some revisedFile)
            (regraded.Data.SubmittedFile |> Option.map (fun submission -> submission.Attachment))

        let legacy = { regraded with Data = { regraded.Data with MockSubmissionStudentId = None } }
        let manualRegrade = State.updateExamScore mockStudent.Id 0 75.0 legacy |> get
        assertEqual "Directly editing a submission grade updates its attachment preview" (Some 75.0)
            (manualRegrade.Data.SubmittedFile |> Option.map (fun submission -> submission.Score))
        let removedMockExam = State.deleteExam mockStudent.Id 0 manualRegrade |> get
        assertEqual "Deleting the graded exam clears its attachment" None removedMockExam.Data.SubmittedFile
        let replacedMock = State.submitMockGrade 85.0 file removedMockExam |> get
        assertEqual "Reattaching a deleted submission retains the same student even after an email change" (Some mockStudent.Id)
            (replacedMock.Data.SubmittedFile |> Option.map (fun submission -> submission.StudentId))

        let removedMock = State.deleteStudent mockStudent.Id regraded |> get
        assertEqual "Deleting the submission's student removes the attachment" None removedMock.Data.SubmittedFile
        let removedAli = State.deleteStudent ali.Id regraded |> get
        assertTrue "Deleting a student removes sign-in access"
            (State.loginUser "ali-updated@example.test" "student-secret" removedAli |> Result.isError)

        let anotherStudent = Domain.seededStudents |> List.last
        let pendingEnrollment = State.issueEnrollmentCode anotherStudent.Id manualRegrade |> get
        verifyPersistence pendingEnrollment.Data

        // Delete student
        let deletedRes = State.deleteStudent zaid.Id sMocked
        assertTrue "Admin can delete student" (Result.isOk deletedRes)
        let sDeleted = Result.defaultWith (fun e -> failwith e) deletedRes
        assertTrue "Deleted student removed" (sDeleted.Data.Students |> List.forall (fun s -> s.Id <> zaid.Id))

        printfn "All class statistics, account, role, grade editing, and persistence tests passed!"
        0
