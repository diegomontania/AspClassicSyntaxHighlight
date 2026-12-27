<%@ Language="VBScript" %>
<%
Option Explicit

' Carrinho de exemplo: Class com Property, Sub e Function.
Class Carrinho
    Private total

    Public Property Get Valor()
        Valor = total
    End Property

    Public Property Let Valor(novo)
        If novo < 0 Then
            total = 0
        Else
            total = novo
        End If
    End Property

    Private Sub Class_Initialize()
        total = 0
    End Sub

    Public Function Somar(preco, quantidade)
        If quantidade <= 0 Then Exit Function
        total = total + _
            (preco * quantidade)
        Somar = total
    End Function
End Class
%>
