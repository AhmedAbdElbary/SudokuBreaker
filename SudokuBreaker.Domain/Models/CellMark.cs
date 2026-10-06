namespace SudokuBreaker.Domain.Models
{
    public enum CellMark
    {
        //Status not determined yet
        None = 0,

        //Cell holds a cat
        Cat = 1,

        //Cell can not hold a cat
        Crossed = 2
    }
}
