namespace StudentGradesApp.Views

open System.Windows.Forms
open StudentGradesApp

module ExamsTableView =

    let view (student: StudentRecord option) =
        let exams = student |> Option.map (fun record -> record.Exams) |> Option.defaultValue []
        if exams.IsEmpty then
            let message = Theme.label "No quizzes recorded yet."
            message.Dock <- DockStyle.Top
            message :> Control
        else
            let table = Theme.grid "My Quiz and Exam Results" [ "Quiz Date", 19.0f; "Quiz Title", 53.0f; "Grade", 13.0f; "Status", 15.0f ]

            for exam in exams do
                table.Rows.Add(
                    box exam.QuizDate,
                    box exam.QuizTitle,
                    box (sprintf "%.1f" exam.Grade),
                    box (Domain.examStatusText exam.QuizStatus)
                ) |> ignore

            table :> Control
