using System.Globalization;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Notifications.Services;

/// <summary>
/// The text of every SMS. Messages are in Bangla: farmers and most buyers read Bangla, and one short language keeps
/// each SMS cheap (a Bangla SMS part holds 70 characters). Numbers use ordinary digits, which every phone shows.
/// </summary>
public static class SmsTexts
{
    /// <summary>"ফসল হাট: আপনার অর্ডার পথে আছে। ড্রাইভার: 01946201001"</summary>
    public static string DeliveryOnTheWay(string? driverPhone)
    {
        if (driverPhone == null)
        {
            return "ফসল হাট: আপনার অর্ডার পথে আছে।";
        }

        return $"ফসল হাট: আপনার অর্ডার পথে আছে। ড্রাইভার: {LocalPhone(driverPhone)}";
    }

    /// <summary>"ফসল হাট: আপনার অর্ডার ট্রাকে ঢাকার পথে রওনা হয়েছে। সকালে পৌঁছে দেওয়া হবে।"</summary>
    public static string TruckLeft(string deliverySlot)
    {
        var when = deliverySlot == "Afternoon" ? "বিকেলে" : "সকালে";
        return $"ফসল হাট: আপনার অর্ডার ট্রাকে ঢাকার পথে রওনা হয়েছে। {when} পৌঁছে দেওয়া হবে।";
    }

    /// <summary>"ফসল হাট: আপনার অর্ডার পৌঁছেছে। মোট ৳930। ধন্যবাদ!"</summary>
    public static string DeliveryCompleted(decimal deliveredTotal)
    {
        return $"ফসল হাট: আপনার অর্ডার পৌঁছেছে। মোট ৳{Amount(deliveredTotal)}। ধন্যবাদ!";
    }

    /// <summary>"ফসল হাট: টমেটো নিয়ে আপনার অভিযোগে ৳60 ওয়ালেটে ফেরত দেওয়া হয়েছে।"</summary>
    public static string ComplaintCredited(string productNameBn, decimal amount)
    {
        return $"ফসল হাট: {productNameBn} নিয়ে আপনার অভিযোগে ৳{Amount(amount)} ওয়ালেটে ফেরত দেওয়া হয়েছে।";
    }

    /// <summary>"ফসল হাট: টমেটো নিয়ে আপনার অভিযোগটি গ্রহণ করা যায়নি। কারণ ওয়েবসাইটে দেখুন।"</summary>
    public static string ComplaintRejected(string productNameBn)
    {
        return $"ফসল হাট: {productNameBn} নিয়ে আপনার অভিযোগটি গ্রহণ করা যায়নি। কারণ ওয়েবসাইটে দেখুন।";
    }

    /// <summary>"ফসল হাট: আপনার অর্ডার অপেক্ষায় আছে। 11/12 10:00-এর মধ্যে ওয়ালেটে ৳300 যোগ করুন, নইলে বাতিল হবে।"</summary>
    public static string OrderOnHold(decimal amountToAdd, DateTimeOffset holdUntil)
    {
        return $"ফসল হাট: আপনার অর্ডার অপেক্ষায় আছে। {LocalTime(holdUntil)}-এর মধ্যে ওয়ালেটে ৳{Amount(amountToAdd)} যোগ করুন, নইলে বাতিল হবে।";
    }

    /// <summary>"ফসল হাট: আপনার সাপ্তাহিক ইনভয়েস ৳2350। 17/12-এর মধ্যে পরিশোধ করুন।"</summary>
    public static string InvoiceIssued(decimal amountDue, DateOnly dueDate)
    {
        var due = dueDate.ToString("dd/MM", CultureInfo.InvariantCulture);
        return $"ফসল হাট: আপনার সাপ্তাহিক ইনভয়েস ৳{Amount(amountDue)}। {due}-এর মধ্যে পরিশোধ করুন।";
    }

    /// <summary>"ফসল হাট: ৳2350-এর ইনভয়েস পরিশোধের শেষ দিন আগামীকাল (17/12)। সময়মতো পরিশোধ করুন।"</summary>
    public static string InvoiceDueTomorrow(decimal amountDue, DateOnly dueDate)
    {
        var due = dueDate.ToString("dd/MM", CultureInfo.InvariantCulture);
        return $"ফসল হাট: ৳{Amount(amountDue)}-এর ইনভয়েস পরিশোধের শেষ দিন আগামীকাল ({due})। সময়মতো পরিশোধ করুন।";
    }

    /// <summary>"ফসল হাট: ৳2350-এর ইনভয়েসের সময় পার হয়েছে। অর্ডারে কিছু যোগ করার আগে পরিশোধ করুন।"</summary>
    public static string InvoiceOverdue(decimal amountDue)
    {
        return $"ফসল হাট: ৳{Amount(amountDue)}-এর ইনভয়েসের সময় পার হয়েছে। অর্ডারে কিছু যোগ করার আগে পরিশোধ করুন।";
    }

    /// <summary>
    /// "ফসল হাট: আপনার অর্ডার ৳930, 10/12 22:00-এ চূড়ান্ত হবে।" and, when money is missing,
    /// " ওয়ালেটে ৳300 যোগ করুন, নইলে অর্ডার আটকে যাবে।"
    /// </summary>
    public static string CutoffReminder(decimal total, DateTimeOffset cutoffAt, decimal amountMissing)
    {
        var text = $"ফসল হাট: আপনার অর্ডার ৳{Amount(total)}, {LocalTime(cutoffAt)}-এ চূড়ান্ত হবে।";
        if (amountMissing > 0)
        {
            text += $" ওয়ালেটে ৳{Amount(amountMissing)} যোগ করুন, নইলে অর্ডার আটকে যাবে।";
        }
        return text;
    }

    /// <summary>"ফসল হাট: আপনার অর্ডার চূড়ান্ত হয়েছে। মোট ৳930। ধন্যবাদ!"</summary>
    public static string OrderConfirmed(decimal total)
    {
        return $"ফসল হাট: আপনার অর্ডার চূড়ান্ত হয়েছে। মোট ৳{Amount(total)}। ধন্যবাদ!";
    }

    /// <summary>"ফসল হাট: ৳500 পেয়েছি, ধন্যবাদ। ওয়ালেটে এখন ৳1200।" or, when still owed, "... এখনো বাকি ৳300।"</summary>
    public static string PaymentReceived(decimal amount, decimal balanceNow)
    {
        var text = $"ফসল হাট: ৳{Amount(amount)} পেয়েছি, ধন্যবাদ।";
        if (balanceNow < 0)
        {
            return text + $" এখনো বাকি ৳{Amount(-balanceNow)}।";
        }
        return text + $" ওয়ালেটে এখন ৳{Amount(balanceNow)}।";
    }

    /// <summary>"ফসল হাট: আপনার অর্ডার 10/12 22:00-এ বাতিল হবে। এখনই ওয়ালেটে ৳160 যোগ করুন।"</summary>
    public static string HoldEnding(decimal amountMissing, DateTimeOffset holdUntil)
    {
        return $"ফসল হাট: আপনার অর্ডার {LocalTime(holdUntil)}-এ বাতিল হবে। এখনই ওয়ালেটে ৳{Amount(amountMissing)} যোগ করুন।";
    }

    /// <summary>"ফসল হাট: এই সপ্তাহে Dhamrai hub-এ আনুন: আলু 50 কেজি, ডিম 10 ডজন।"</summary>
    public static string FarmerAllocation(FarmerAllocationInfo farmer)
    {
        var items = new List<string>();
        foreach (var item in farmer.Items)
        {
            items.Add($"{item.ProductNameBn} {Amount(item.Quantity)} {UnitName(item.Unit)}");
        }

        return $"ফসল হাট: এই সপ্তাহে {farmer.HubName}-এ আনুন: {string.Join(", ", items)}।";
    }

    private static string UnitName(string unit)
    {
        if (unit == "Kg")
        {
            return "কেজি";
        }
        if (unit == "Dozen")
        {
            return "ডজন";
        }
        return "টি";
    }

    // A moment as Bangladesh day and time: "10/12 22:00".
    private static string LocalTime(DateTimeOffset moment)
    {
        return BangladeshTime.ToLocal(moment).ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
    }

    // 50 -> "50", 2.5 -> "2.5", 930.50 -> "930.5"
    private static string Amount(decimal value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    // "+8801946201001" -> "01946201001": the way people write numbers in Bangladesh.
    private static string LocalPhone(string phoneNumber)
    {
        return phoneNumber.StartsWith("+88") ? phoneNumber[3..] : phoneNumber;
    }
}
