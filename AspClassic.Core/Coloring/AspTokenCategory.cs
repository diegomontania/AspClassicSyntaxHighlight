namespace AspClassic.Core.Coloring
{
    // Marco 1 fase 2: categorias de cor por token, mapa do documento
    // "asp-classic-support-mapa-de-cores-e-keywords" (seções 4/5/7 com as
    // correções da seção 9). O VSIX renderiza via classifier do buffer
    // visual (WebFormsProjection).
    public enum AspTokenCategory
    {
        None,
        ControlFlow,   // keyword.control: If Then Else For Next Do Loop...
        VbKeyword,     // storage.type: Dim Function Sub Call Set ...
        Modifier,      // storage.modifier: Private Public Default
        ConstantLanguage, // Empty False Nothing Null True
        Operator,      // Mod And Not Or Xor Is Eqv Imp
        VbString,      // "" dentro de string é consumido pelo lexer, sem categoria própria
        VbComment,
        VbNumber,
        AspDelimiter,
        FunctionName,  // entity.name.function: nome na definição
        AspObject,     // support.class: Request Response Server ...
        IntrinsicCollection, // Form QueryString Cookies ...
        IntrinsicMember,     // Write Redirect MapPath ... (só após ".")
        IntrinsicActionMember, // Write, Lock, Unlock (exceção azul, após ".")
        BuiltinFunction,     // support.function.vb: CStr UBound ...
        BuiltinConstant,     // vbCrLf vbTextCompare ...
        EventHandler,  // Session_OnStart Class_Initialize ...
        Variable,      // identificador comum (variável) — cinza
    }
}
