namespace Bryllupsbordplan.Domain;

// These values are stored in SQLite. Keep existing values when adding portraits.
public enum GuestPortrait
{
    Neutral = 0,
    Bridesmaid = 1,
    Groom = 2,
    OlderWoman = 3,
    OlderMan = 4,
    WomanBlond = 10,
    WomanBrown = 11,
    WomanBlack = 12,
    WomanOrange = 13,
    ManBlond = 20,
    ManBrown = 21,
    ManBlack = 22,
    ManOrange = 23,
    ManBald = 24,
    GirlBlond = 30,
    GirlBrown = 31,
    GirlBlack = 32,
    GirlOrange = 33,
    BoyBlond = 40,
    BoyBrown = 41,
    BoyBlack = 42,
    BoyOrange = 43,
    TeenGirlBlond = 50,
    TeenGirlBrown = 51,
    TeenGirlBlack = 52,
    TeenGirlOrange = 53,
    TeenBoyBlond = 60,
    TeenBoyBrown = 61,
    TeenBoyBlack = 62,
    TeenBoyOrange = 63,
    BrideVeil = 64,
    GroomBowTie = 65,
    BestPerson = 66,
    FlowerGirl = 67,
    RingBearer = 68
}

public readonly record struct GuestAppearance(GuestPortrait Portrait, bool WearsGlasses);
