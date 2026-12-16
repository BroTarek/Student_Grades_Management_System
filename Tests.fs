namespace StudentGradesApp

open System
open System.IO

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
        assertTrue "Viewer cannot issue enrollment codes" (State.issueEnrollmentCode ali.Id studentHome |> Result.isError)

        let sAdminHome = State.loginUser "huda@school.edu" "admin123" (State.logout studentHome) |> get
        assertTrue "Teacher remains available after student enrollment" sAdminHome.LoggedInUser.IsSome
        assertTrue "Grade 13 rejected" (State.addStudent "Test" "t@test.com" 13 sAdminHome |> Result.isError)
        assertTrue "A malformed email is rejected" (State.addStudent "Test" "t@@test.com" 5 sAdminHome |> Result.isError)
        assertTrue "Missing student edit fails"
            (State.updateStudent Guid.Empty "Missing" "missing@example.test" 5 sAdminHome |> Result.isError)
        assertTrue "Missing student deletion fails" (State.deleteStudent Guid.Empty sAdminHome |> Result.isError)

        // Add student (also generates dummy exams)
        let addedRes = State.addStudent "Zaid Rami" "zaid@school.edu" 8 sAdminHome
        assertTrue "Admin can add student" (Result.isOk addedRes)
        let sAdded = Result.defaultWith (fun e -> failwith e) addedRes
        assertEqual "Student count increased" (sAdminHome.Data.Students.Length + 1) sAdded.Data.Students.Length

        // Verify dummy exams generated for newly added student
        let zaid = sAdded.Data.Students |> List.find (fun s -> s.Email = "zaid@school.edu")
        assertTrue "New student has dummy exams" (not zaid.Exams.IsEmpty)
        assertEqual "New student dummy exam count" 3 zaid.Exams.Length

        // Verify highest and lowest average helper
        let highestOpt, lowestOpt = Domain.highestAndLowestAverageStudents sAdded.Data.Students
        assertTrue "Highest average student found" (Option.isSome highestOpt)
        assertTrue "Lowest average student found" (Option.isSome lowestOpt)
        let _, highestAvg = highestOpt.Value
        let lowestStudent, lowestAvg = lowestOpt.Value
        assertTrue "Highest avg >= lowest avg" (highestAvg >= lowestAvg)
        assertEqual "Lowest avg student is Ali (25.0)" "one@gmail.com" lowestStudent.Email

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

        let removedMock = State.deleteStudent mockStudent.Id regraded |> get
        assertEqual "Deleting the submission's student removes the attachment" None removedMock.Data.SubmittedFile
        let removedAli = State.deleteStudent ali.Id regraded |> get
        assertTrue "Deleting a student removes sign-in access"
            (State.loginUser "ali-updated@example.test" "student-secret" removedAli |> Result.isError)

        let anotherStudent = Domain.seededStudents |> List.last
        let pendingEnrollment = State.issueEnrollmentCode anotherStudent.Id regraded |> get
        verifyPersistence pendingEnrollment.Data

        // Delete student
        let deletedRes = State.deleteStudent zaid.Id sMocked
        assertTrue "Admin can delete student" (Result.isOk deletedRes)
        let sDeleted = Result.defaultWith (fun e -> failwith e) deletedRes
        assertTrue "Deleted student removed" (sDeleted.Data.Students |> List.forall (fun s -> s.Id <> zaid.Id))

        printfn "All domain, account, role, CRUD, regrading, and persistence tests passed!"
        0
