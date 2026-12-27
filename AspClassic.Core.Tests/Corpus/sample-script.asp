<html>
<head>
<script language="javascript">
// Palavras de VBScript dentro de JS nao abrem bloco:
// If x Then
function trocar(a) {
    if (a) { return "Sub X()"; }
    return "";
}
</script>
<style>
.if { color: red; }
</style>
<script language="vbscript" runat="server">
Function Dobro(n)
    Dobro = n * 2
End Function

Sub Avisar()
    If Dobro(2) = 4 Then
        Response.Write "ok"
    End If
End Sub
</script>
</head>
<!-- If comentario Then -->
</html>
