namespace StudentGradesApp.Views

open System.Globalization
open System.Windows.Forms
open StudentGradesApp

module ExamsTableView =

    let createGrid name =
        Theme.grid name [ "Quiz Date", 19.0f; "Quiz Title", 53.0f; "Score", 13.0f; "Status", 15.0f ]

    let showExams (table: DataGridView) (exams: ExamRecord list) =
        table.Rows.Clear()
        for index, exam in List.indexed exams do
            let row =
                table.Rows.Add(
                    box exam.QuizDate,
                    box exam.QuizTitle,
                    box (exam.Grade.ToString(CultureInfo.CurrentCulture)),
                    box (Domain.examStatusText exam.QuizStatus)
                )
            table.Rows[row].Tag <- index

    let view (student: StudentRecord option) =
        let exams = student |> Option.map (fun record -> record.Exams) |> Option.defaultValue []
        if exams.IsEmpty then
            let message = Theme.label "No quizzes recorded yet."
            message.Dock <- DockStyle.Top
            message :> Control
        else
            let table = createGrid "My Quiz and Exam Results"
            showExams table exams
            table :> Control
