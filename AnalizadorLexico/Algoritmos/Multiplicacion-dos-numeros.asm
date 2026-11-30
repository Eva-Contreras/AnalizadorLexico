.MODEL SMALL
.STACK 100H

.DATA
    A DW ?
    B DW ?
    R DW ?
    t1 DW ?
    MSG1 DB "Ingresa el primer numero:", '$'
    MSG2 DB "Ingresa el segundo numero:", '$'
    MSG3 DB "La multiplicacion es:", '$'

.CODE
MAIN PROC
    MOV AX, @DATA
    MOV DS, AX

    ; 1: (=, 0, , A)
    MOV AX, 0
    MOV A, AX
    ; 2: (=, 0, , B)
    MOV AX, 0
    MOV B, AX
    ; 3: (=, 0, , R)
    MOV AX, 0
    MOV R, AX
    ; 4: (PRINT, "Ingresa el primer numero:", , )
    MOV DX, OFFSET MSG1
    MOV AH, 9
    INT 21H
    MOV AH, 2
    MOV DL, 13
    INT 21H
    MOV DL, 10
    INT 21H
    ; 5: (READ, A, , )
    CALL LEER_NUM
    MOV A, AX
    ; 6: (PRINT, "Ingresa el segundo numero:", , )
    MOV DX, OFFSET MSG2
    MOV AH, 9
    INT 21H
    MOV AH, 2
    MOV DL, 13
    INT 21H
    MOV DL, 10
    INT 21H
    ; 7: (READ, B, , )
    CALL LEER_NUM
    MOV B, AX
    ; 8: (*, A, B, t1)
    MOV AX, A
    MOV BX, B
    IMUL BX
    MOV t1, AX
    ; 9: (=, t1, , R)
    MOV AX, t1
    MOV R, AX
    ; 10: (+, "La multiplicacion es:", t1, t2) -> concatenaci?n, se imprime por partes
    ; 11: (PRINT, t2, , )
    MOV DX, OFFSET MSG3
    MOV AH, 9
    INT 21H
    MOV AX, t1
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

LEER_NUM PROC
    PUSH BX
    PUSH CX
    PUSH DX
    XOR BX, BX
    XOR CX, CX
LEER_CAR:
    MOV AH, 1
    INT 21H
    CMP AL, '-'
    JNE NO_NEGATIVO
    MOV CX, 1
    JMP LEER_CAR
NO_NEGATIVO:
    CMP AL, 13
    JE FIN_LEER
    CMP AL, '0'
    JB LEER_CAR
    CMP AL, '9'
    JA LEER_CAR
    SUB AL, '0'
    XOR AH, AH
    PUSH AX
    MOV AX, 10
    MUL BX
    MOV BX, AX
    POP AX
    ADD BX, AX
    JMP LEER_CAR
FIN_LEER:
    CMP CX, 0
    JE FIN_SIGNO
    NEG BX
FIN_SIGNO:
    MOV DL, 10
    MOV AH, 2
    INT 21H
    POP DX
    POP CX
    MOV AX, BX
    POP BX
    RET
LEER_NUM ENDP

END MAIN
