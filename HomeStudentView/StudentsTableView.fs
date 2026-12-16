namespace StudentGradesApp.Views

open System
open System.Windows.Forms
open StudentGradesApp

module StudentsTableView =

    let view (students: StudentRecord list) =
        let table =
            Theme.grid "Students Directory" [
                "Student Name", 23.0f
                "Grade", 9.0f
                "Email", 38.0f
                "Average", 15.0f
                "Statistics", 15.0f
            ]

        for student in students do
            let average =
                if student.Exams.IsEmpty then "—"
                else sprintf "%.1f%%" (Domain.calculateAverage student.Exams)

            let statistics =
                if student.Exams.IsEmpty then "—"
                else Domain.calculateStatistics student.Exams |> Domain.statusText

            let index = table.Rows.Add(box student.Name, box student.Grade, box student.Email, box average, box statistics)
            table.Rows[index].Tag <- student.Id

        table

    let selectedStudent (table: DataGridView) (students: StudentRecord list) =
        if table.SelectedRows.Count <> 1 then None
        else
            match table.SelectedRows[0].Tag with
            | :? Guid as id -> students |> List.tryFind (fun student -> student.Id = id)
            | _ -> None
