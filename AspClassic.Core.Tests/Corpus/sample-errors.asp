<%
' If comentado Then
Rem For i = 1 To 2
Function Ler(caminho)
    Dim texto : texto = "Sub ""Falsa"" ()"
    On Error Resume Next
    For i = 1 To 5
        On Error Resume Next
        texto = texto & i
    Next
    On Error GoTo 0
    If Err.Number <> 0 _
        And Len(texto) > 0 Then
        Ler = ""
    Else
        Ler = texto
    End If
    If Ler = "" Then Ler = "vazio" Else Ler = Trim(Ler)
End Function
%>
