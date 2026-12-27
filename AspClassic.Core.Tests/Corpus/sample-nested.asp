<!--#include file="lib.asp"-->
<%
Dim i, j, cor
For i = 1 To 3
    For Each j In Array("a", "b")
        Select Case j
            Case "a"
                cor = "azul"
            Case Else
                If i = 2 Then
                    cor = "verde"
                ElseIf i = 3 Then
                    cor = "End If"
                End If
        End Select
    Next
Next
%>
<table>
<% Do While Not rs.EOF %>
  <tr>
    <% If rs("ativo") Then %>
    <td><%= rs("nome") %></td>
    <% Else %>
    <td>-</td>
    <% End If %>
  </tr>
<%
    rs.MoveNext
Loop
%>
</table>
<%
With Response
    .Write "fim"
End With

While i > 0
    i = i - 1
Wend
%>
