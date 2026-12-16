.MODEL SMALL
.STACK 100H

.DATA
    SUMA DW ?
    C DW ?
    t1 DW ?
    t2 DW ?
    t3 DW ?
    MSG1 DB "La suma total es:", '$'

.CODE
MAIN PROC
    MOV AX, @DATA
    MOV DS, AX

    ; 1: (=, 0, , SUMA)
    MOV AX, 0
    MOV SUMA, AX
    ; 2: (=, 1, , C)
    MOV AX, 1
    MOV C, AX
    ; 3: (=, 1, , C)
    MOV AX, 1
    MOV C, AX
L1:
    ; 5: (<=, C, 10, t1)
    MOV AX, C
    CMP AX, 10
    MOV t1, 1
    JLE CMP_FIN1
    MOV t1, 0
CMP_FIN1:
    ; 6: (IF_TRUE, t1, , L2)
    MOV AX, t1
    CMP AX, 0
    JE CMP_FIN2
    JMP L2
CMP_FIN2:
    ; 7: (GOTO, , , L3)
    JMP L3
L2:
    ; 9: (+, SUMA, C, t2)
    MOV AX, SUMA
    ADD AX, C
    MOV t2, AX
    ; 10: (=, t2, , SUMA)
    MOV AX, t2
    MOV SUMA, AX
    ; 11: (+, C, 1, t3)
    MOV AX, C
    ADD AX, 1
    MOV t3, AX
    ; 12: (=, t3, , C)
    MOV AX, t3
    MOV C, AX
    ; 13: (GOTO, , , L1)
    JMP L1
L3:
    ; 15: (+, "La suma total es:", SUMA, t4) -> concatenaci?n, se imprime por partes
    ; 16: (PRINT, t4, , )
    MOV DX, OFFSET MSG1
    MOV AH, 9
    INT 21H
    MOV AX, SUMA
    CALL IMPRIMIR_NUM
    MOV AH, 2
    MOV DL, 13
    INT 21H
    MOV DL, 10
    INT 21H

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
