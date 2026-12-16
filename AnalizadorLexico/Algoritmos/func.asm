.MODEL SMALL
.STACK 100H

.DATA
    valor1 DW ?
    valor2 DW ?
    resultado DW ?
    t1 DW ?

.CODE
MAIN PROC
    MOV AX, @DATA
    MOV DS, AX

    ; 1: (=, 10, , valor1)
    MOV AX, 10
    MOV valor1, AX
    ; 2: (=, 20, , valor2)
    MOV AX, 20
    MOV valor2, AX
    ; 3: (=, 0, , resultado)
    MOV AX, 0
    MOV resultado, AX
    ; 4: (PARAM, valor1, 1, )
    MOV AX, valor1
    PUSH AX
    ; 5: (PARAM, valor2, 2, )
    MOV AX, valor2
    PUSH AX
    ; 6: (CALL, Sumar, 2, t1)
    CALL __FUNC1
    ADD SP, 4
    MOV t1, AX
    ; 7: (=, t1, , resultado)
    MOV AX, t1
    MOV resultado, AX
    ; 8: (PRINT, resultado, , )
    MOV AX, resultado
    CALL IMPRIMIR_NUM
    MOV AH, 2
    MOV DL, 13
    INT 21H
    MOV DL, 10
    INT 21H
    ; 9: (GOTO, , , L1)
    JMP L1
__FUNC1:
    ; 10: (FUNC_BEGIN, , , Sumar)
    PUSH BP
    MOV BP, SP
    SUB SP, 4
    ; 11: (=, 0, , suma)
    MOV AX, 0
    MOV WORD PTR [BP-2], AX
    ; 12: (+, num1, num2, t2)
    MOV AX, WORD PTR [BP+6]
    ADD AX, WORD PTR [BP+4]
    MOV WORD PTR [BP-4], AX
    ; 13: (=, t2, , suma)
    MOV AX, WORD PTR [BP-4]
    MOV WORD PTR [BP-2], AX
    ; 14: (RETURN, suma, , )
    MOV AX, WORD PTR [BP-2]
    MOV SP, BP
    POP BP
    RET
    ; 15: (RETURN, , , )
    MOV SP, BP
    POP BP
    RET
L1:

    MOV AH, 4CH
    INT 21H
MAIN ENDP

IMPRIMIR_NUM PROC
    PUSH AX
    PUSH BX
    PUSH CX
    PUSH DX
    CMP AX, 0
    JGE POSITIVO
    PUSH AX
    MOV DL, '-'
    MOV AH, 2
    INT 21H
    POP AX
    NEG AX
POSITIVO:
    MOV BX, 10
    XOR CX, CX
DIVIDIR:
    XOR DX, DX
    DIV BX
    PUSH DX
    INC CX
    CMP AX, 0
    JNE DIVIDIR
MOSTRAR:
    POP DX
    ADD DL, '0'
    MOV AH, 2
    INT 21H
    LOOP MOSTRAR
    POP DX
    POP CX
    POP BX
    POP AX
    RET
IMPRIMIR_NUM ENDP

END MAIN
