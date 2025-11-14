# Biểu Đồ Activity - Hệ Thống Quản Lý Thư Viện

## 1. Luồng Đăng Nhập và Đăng Ký

```mermaid
flowchart TD
    Start([Bắt đầu]) --> LoginPage[Hiển thị trang đăng nhập]
    LoginPage --> UserAction{Người dùng chọn}
    UserAction -->|Đăng nhập| LoginForm[Nhập Email và Password]
    UserAction -->|Đăng ký| RegisterForm[Nhập thông tin đăng ký]
    
    LoginForm --> ValidateLogin{Validate form}
    ValidateLogin -->|Không hợp lệ| LoginForm
    ValidateLogin -->|Hợp lệ| CheckCredentials[Kiểm tra thông tin đăng nhập]
    CheckCredentials --> LoginResult{Đăng nhập thành công?}
    LoginResult -->|Thành công| CheckRole{Kiểm tra Role}
    LoginResult -->|Thất bại| LoginError[Hiển thị lỗi]
    LoginError --> LoginForm
    
    CheckRole -->|Admin/Librarian| AdminDashboard[Chuyển đến Admin Dashboard]
    CheckRole -->|Member| MemberDashboard[Chuyển đến Member Dashboard]
    
    RegisterForm --> ValidateRegister{Validate form}
    ValidateRegister -->|Không hợp lệ| RegisterForm
    ValidateRegister -->|Hợp lệ| CheckEmail[Kiểm tra Email đã tồn tại?]
    CheckEmail -->|Đã tồn tại| EmailError[Hiển thị lỗi Email đã tồn tại]
    EmailError --> RegisterForm
    CheckEmail -->|Chưa tồn tại| CreateUser[Tạo ApplicationUser]
    CreateUser --> CreateMember[Tạo Member record]
    CreateMember --> AssignRole[Gán role Member]
    AssignRole --> RegisterSuccess[Đăng ký thành công]
    RegisterSuccess --> LoginPage
    
    AdminDashboard --> End([Kết thúc])
    MemberDashboard --> End
```

## 2. Luồng Mượn Sách (Member)

```mermaid
flowchart TD
    Start([Member đăng nhập]) --> BrowseBooks[Duyệt danh sách sách]
    BrowseBooks --> SelectBook[Chọn sách muốn mượn]
    SelectBook --> ViewBookDetails[Xem chi tiết sách]
    ViewBookDetails --> CheckAvailable{Kiểm tra sách còn?}
    CheckAvailable -->|Không còn| NotAvailable[Thông báo sách không còn]
    NotAvailable --> BrowseBooks
    CheckAvailable -->|Còn| RequestLoan[Yêu cầu mượn sách]
    RequestLoan --> CreateLoanRequest[Tạo Loan với Status = Pending]
    CreateLoanRequest --> WaitApproval[Chờ Admin duyệt]
    WaitApproval --> AdminAction{Admin xử lý}
    AdminAction -->|Từ chối| Rejected[Loan Status = Rejected]
    AdminAction -->|Duyệt| Approved[Loan Status = Pending]
    Approved --> CheckPaymentMethod{Phương thức thanh toán?}
    CheckPaymentMethod -->|PayOS| CreatePaymentLink[Tạo Payment Link PayOS]
    CheckPaymentMethod -->|Tại quầy| OnDelivery[Đợi thanh toán tại quầy]
    CreatePaymentLink --> RedirectPayOS[Chuyển hướng đến PayOS]
    RedirectPayOS --> PayOSPayment[Thanh toán trên PayOS]
    PayOSPayment --> PaymentResult{Kết quả thanh toán}
    PaymentResult -->|Thành công| PaymentSuccess[PayOS redirect về Success page]
    PaymentResult -->|Hủy| PaymentCancel[PayOS redirect về Cancel page]
    PaymentSuccess --> UpdatePaymentStatus[Cập nhật Payment Status = Paid]
    UpdatePaymentStatus --> UpdateLoanStatus[Cập nhật Loan Status = Borrowed]
    UpdateLoanStatus --> DecreaseBookCopies[Giảm AvailableCopies của sách]
    DecreaseBookCopies --> LoanActive[Phiếu mượn đã kích hoạt]
    OnDelivery --> AdminConfirmPayment[Admin xác nhận thanh toán]
    AdminConfirmPayment --> UpdateLoanStatus
    LoanActive --> End([Hoàn thành])
    Rejected --> End
    PaymentCancel --> End
```

## 3. Luồng Tạo Phiếu Mượn (Admin)

```mermaid
flowchart TD
    Start([Admin đăng nhập]) --> AdminLoansPage[Trang quản lý phiếu mượn]
    AdminLoansPage --> CreateLoan[Chọn Tạo phiếu mượn mới]
    CreateLoan --> SelectMember[Chọn thành viên]
    SelectMember --> CheckMemberExists{Thành viên đã tồn tại?}
    CheckMemberExists -->|Chưa có| QuickCreateMember[Hiển thị modal tạo thành viên nhanh]
    QuickCreateMember --> FillMemberInfo[Điền thông tin thành viên]
    FillMemberInfo --> SubmitMember[Tạo tài khoản thành viên]
    SubmitMember --> CheckMemberExists
    CheckMemberExists -->|Đã có| SelectBook[Chọn sách]
    SelectBook --> CheckBookAvailable{Kiểm tra sách còn?}
    CheckBookAvailable -->|Không còn| BookNotAvailable[Thông báo sách không còn]
    BookNotAvailable --> SelectBook
    CheckBookAvailable -->|Còn| FillLoanInfo[Điền thông tin phiếu mượn]
    FillLoanInfo --> SelectPaymentMethod[Chọn phương thức thanh toán]
    SelectPaymentMethod --> PaymentMethod{Phương thức?}
    PaymentMethod -->|PayOS| CreateLoanPending[Tạo Loan Status = Pending]
    PaymentMethod -->|Tại quầy| CreateLoanPending
    CreateLoanPending --> SaveLoan[Lưu Loan vào database]
    SaveLoan --> CheckPaymentMethod2{Phương thức thanh toán?}
    CheckPaymentMethod2 -->|PayOS| CreatePaymentLink[Tạo Payment Link PayOS]
    CheckPaymentMethod2 -->|Tại quầy| LoanCreated[Phiếu mượn đã tạo - chờ thanh toán]
    CreatePaymentLink --> RedirectPayOS[Chuyển hướng đến PayOS]
    RedirectPayOS --> PayOSPayment[Thanh toán trên PayOS]
    PayOSPayment --> PaymentResult{Kết quả thanh toán}
    PaymentResult -->|Thành công| PaymentSuccess[PayOS redirect về Success page]
    PaymentResult -->|Hủy| PaymentCancel[PayOS redirect về Cancel page]
    PaymentSuccess --> UpdatePaymentStatus[Cập nhật Payment Status = Paid]
    UpdatePaymentStatus --> UpdateLoanStatus[Cập nhật Loan Status = Borrowed]
    UpdateLoanStatus --> DecreaseBookCopies[Giảm AvailableCopies của sách]
    DecreaseBookCopies --> LoanActive[Phiếu mượn đã kích hoạt]
    LoanCreated --> AdminConfirmPayment[Admin xác nhận thanh toán tại quầy]
    AdminConfirmPayment --> UpdateLoanStatus
    LoanActive --> End([Hoàn thành])
    PaymentCancel --> End
```

## 4. Luồng Thanh Toán PayOS (Chi Tiết)

```mermaid
flowchart TD
    Start([Bắt đầu thanh toán]) --> CreatePaymentRequest[Tạo Payment Request]
    CreatePaymentRequest --> CallPayOSAPI[Gọi PayOS API tạo payment link]
    CallPayOSAPI --> PayOSResponse{PayOS trả về?}
    PayOSResponse -->|Lỗi| PaymentError[Hiển thị lỗi thanh toán]
    PaymentError --> End([Kết thúc])
    PayOSResponse -->|Thành công| SavePaymentRecord[Lưu Payment record vào DB]
    SavePaymentRecord --> StorePayOSCode[Lưu PayOSCode và orderCode]
    StorePayOSCode --> RedirectUser[Chuyển hướng user đến PayOS]
    RedirectUser --> UserPayment[User thanh toán trên PayOS]
    UserPayment --> PaymentDecision{User quyết định?}
    PaymentDecision -->|Thanh toán thành công| PayOSSuccessRedirect[PayOS redirect về Success URL]
    PaymentDecision -->|Hủy thanh toán| PayOSCancelRedirect[PayOS redirect về Cancel URL]
    
    PayOSSuccessRedirect --> SuccessPage[Payment/Success page]
    SuccessPage --> ParseURLParams[Parse URL parameters:<br/>code, status, orderCode, id]
    ParseURLParams --> FindPayment{Tìm Payment record}
    FindPayment -->|Theo id PayOSCode| PaymentFound1[Payment found]
    FindPayment -->|Theo orderCode| PaymentFound2[Payment found]
    FindPayment -->|Theo paymentId| PaymentFound3[Payment found]
    FindPayment -->|Không tìm thấy| PaymentNotFound[Payment not found]
    PaymentNotFound --> End
    
    PaymentFound1 --> CheckStatus{status === 'PAID'?}
    PaymentFound2 --> CheckStatus
    PaymentFound3 --> CheckStatus
    CheckStatus -->|Có| CheckAlreadyPaid{Payment đã Paid?}
    CheckStatus -->|Không| ShowProcessing[Hiển thị trạng thái đang xử lý]
    ShowProcessing --> End
    
    CheckAlreadyPaid -->|Đã Paid| SkipUpdate[Bỏ qua update]
    CheckAlreadyPaid -->|Chưa Paid| StartTransaction[Bắt đầu Database Transaction]
    SkipUpdate --> End
    
    StartTransaction --> UpdatePaymentStatus[Cập nhật Payment.Status = 'Paid']
    UpdatePaymentStatus --> CheckPaymentType{PaymentType?}
    CheckPaymentType -->|LoanFee| CheckLoanStatus{Loan.Status = 'Pending'?}
    CheckPaymentType -->|Fine| UpdateFineAmount[Cập nhật FineAmount]
    UpdateFineAmount --> CommitTransaction[Commit Transaction]
    
    CheckLoanStatus -->|Có| UpdateLoanStatus[Cập nhật Loan.Status = 'Borrowed']
    CheckLoanStatus -->|Không| CommitTransaction
    UpdateLoanStatus --> DecreaseBookCopies[Giảm Book.AvailableCopies]
    DecreaseBookCopies --> CommitTransaction
    CommitTransaction --> ReloadPayment[Reload Payment từ DB]
    ReloadPayment --> FinalCheck{Loan vẫn Pending?}
    FinalCheck -->|Có| FinalUpdate[Cập nhật Loan status lần cuối]
    FinalCheck -->|Không| ShowSuccessPage
    FinalUpdate --> ShowSuccessPage[Hiển thị trang Success]
    ShowSuccessPage --> End
    
    PayOSCancelRedirect --> CancelPage[Payment/Cancel page]
    CancelPage --> End
    
    Note1[PayOS Webhook<br/>cũng có thể gọi<br/>để xác nhận thanh toán] -.->|Async| WebhookHandler[Webhook Handler]
    WebhookHandler --> VerifyWebhook[Verify webhook signature]
    VerifyWebhook -->|Valid| ProcessWebhook[Xử lý webhook tương tự Success page]
    VerifyWebhook -->|Invalid| RejectWebhook[Từ chối webhook]
    ProcessWebhook --> UpdatePaymentStatus
    RejectWebhook --> End
```

## 5. Luồng Trả Sách

```mermaid
flowchart TD
    Start([Bắt đầu]) --> UserType{Loại người dùng?}
    UserType -->|Member| MemberReturnFlow[Luồng Member trả sách]
    UserType -->|Admin| AdminReturnFlow[Luồng Admin trả sách]
    
    MemberReturnFlow --> MemberLogin[Member đăng nhập]
    MemberLogin --> ViewMyLoans[Xem danh sách phiếu mượn của mình]
    ViewMyLoans --> SelectLoanToReturn[Chọn phiếu mượn muốn trả]
    SelectLoanToReturn --> CheckLoanStatus{Loan.Status?}
    CheckLoanStatus -->|Borrowed| RequestReturn[Yêu cầu trả sách]
    CheckLoanStatus -->|Khác| CannotReturn[Không thể trả sách]
    CannotReturn --> ViewMyLoans
    RequestReturn --> CreateReturnRequest[Tạo Return Request]
    CreateReturnRequest --> WaitAdminConfirm[Chờ Admin xác nhận]
    WaitAdminConfirm --> AdminConfirmReturn[Admin xác nhận trả sách]
    
    AdminReturnFlow --> AdminLogin[Admin đăng nhập]
    AdminLogin --> AdminLoansPage[Trang quản lý phiếu mượn]
    AdminLoansPage --> SelectLoan[Chọn phiếu mượn]
    SelectLoan --> ViewLoanDetails[Xem chi tiết phiếu mượn]
    ViewLoanDetails --> CheckLoanStatus2{Loan.Status?}
    CheckLoanStatus2 -->|Borrowed| ProcessReturn[Xử lý trả sách]
    CheckLoanStatus2 -->|Khác| CannotReturn2[Không thể trả sách]
    CannotReturn2 --> AdminLoansPage
    
    ProcessReturn --> CheckOverdue{Quá hạn?}
    AdminConfirmReturn --> CheckOverdue
    CheckOverdue -->|Có| CalculateFine[Tính phí phạt]
    CheckOverdue -->|Không| NoFine[Không có phí phạt]
    CalculateFine --> CheckFinePaid{Đã thanh toán phí?}
    CheckFinePaid -->|Chưa| CreateFinePayment[Tạo Payment cho Fine]
    CheckFinePaid -->|Đã| UpdateLoanStatus
    CreateFinePayment --> RedirectToPayFine[Chuyển hướng đến thanh toán phí]
    RedirectToPayFine --> PayFine[Thanh toán phí phạt]
    PayFine --> FinePaid{Thanh toán thành công?}
    FinePaid -->|Thành công| UpdateLoanStatus
    FinePaid -->|Thất bại| FinePaymentFailed[Thanh toán phí thất bại]
    FinePaymentFailed --> End([Kết thúc])
    
    NoFine --> UpdateLoanStatus[Cập nhật Loan.Status = 'Returned']
    UpdateLoanStatus --> IncreaseBookCopies[Tăng Book.AvailableCopies]
    IncreaseBookCopies --> SetReturnDate[Set Loan.ReturnDate = DateTime.Now]
    SetReturnDate --> SaveChanges[Lưu thay đổi vào DB]
    SaveChanges --> ReturnSuccess[Trả sách thành công]
    ReturnSuccess --> End
```

## 6. Luồng Quản Lý Sách (Admin)

```mermaid
flowchart TD
    Start([Admin đăng nhập]) --> AdminBooksPage[Trang quản lý sách]
    AdminBooksPage --> BookAction{Thao tác?}
    BookAction -->|Xem danh sách| ListBooks[Hiển thị danh sách sách]
    BookAction -->|Tạo mới| CreateBook[Hiển thị form tạo sách]
    BookAction -->|Chỉnh sửa| EditBook[Hiển thị form chỉnh sửa]
    BookAction -->|Xóa| DeleteBook[Xóa sách]
    BookAction -->|Xem chi tiết| ViewBookDetails[Xem chi tiết sách]
    
    ListBooks --> FilterSearch[Lọc/Tìm kiếm sách]
    FilterSearch --> DisplayResults[Hiển thị kết quả]
    DisplayResults --> AdminBooksPage
    
    CreateBook --> FillBookInfo[Điền thông tin sách:<br/>- Title<br/>- Author<br/>- Category<br/>- ISBN<br/>- TotalCopies<br/>- AvailableCopies<br/>- Description]
    FillBookInfo --> UploadImage[Upload ảnh bìa sách]
    UploadImage --> ValidateBookInfo{Validate thông tin?}
    ValidateBookInfo -->|Không hợp lệ| FillBookInfo
    ValidateBookInfo -->|Hợp lệ| SaveBook[Lưu sách vào DB]
    SaveBook --> BookCreated[Thông báo tạo sách thành công]
    BookCreated --> AdminBooksPage
    
    EditBook --> LoadBookData[Load dữ liệu sách hiện tại]
    LoadBookData --> EditBookInfo[Chỉnh sửa thông tin sách]
    EditBookInfo --> UpdateImage{Update ảnh?}
    UpdateImage -->|Có| UploadNewImage[Upload ảnh mới]
    UpdateImage -->|Không| ValidateEditInfo
    UploadNewImage --> ValidateEditInfo{Validate thông tin?}
    ValidateEditInfo -->|Không hợp lệ| EditBookInfo
    ValidateEditInfo -->|Hợp lệ| UpdateBook[Cập nhật sách trong DB]
    UpdateBook --> BookUpdated[Thông báo cập nhật thành công]
    BookUpdated --> AdminBooksPage
    
    DeleteBook --> CheckBookInUse{Sách đang được mượn?}
    CheckBookInUse -->|Có| CannotDelete[Không thể xóa sách đang được mượn]
    CheckBookInUse -->|Không| ConfirmDelete{Xác nhận xóa?}
    CannotDelete --> AdminBooksPage
    ConfirmDelete -->|Hủy| AdminBooksPage
    ConfirmDelete -->|Xác nhận| DeleteBookRecord[Xóa sách khỏi DB]
    DeleteBookRecord --> BookDeleted[Thông báo xóa thành công]
    BookDeleted --> AdminBooksPage
    
    ViewBookDetails --> ShowBookInfo[Hiển thị thông tin sách:<br/>- Chi tiết sách<br/>- Lịch sử mượn<br/>- Số lượng còn lại]
    ShowBookInfo --> AdminBooksPage
```

## 7. Luồng Tổng Quan Hệ Thống

```mermaid
flowchart TD
    Start([Người dùng truy cập hệ thống]) --> CheckAuth{Đã đăng nhập?}
    CheckAuth -->|Chưa| LoginPage[Trang đăng nhập/đăng ký]
    CheckAuth -->|Rồi| CheckRole{Kiểm tra Role}
    
    LoginPage --> Login[Đăng nhập]
    LoginPage --> Register[Đăng ký]
    Login --> CheckAuth
    Register --> CheckAuth
    
    CheckRole -->|Admin/Librarian| AdminArea[Khu vực Admin]
    CheckRole -->|Member| MemberArea[Khu vực Member]
    
    AdminArea --> AdminDashboard[Dashboard Admin]
    AdminDashboard --> AdminFeatures{Chức năng Admin}
    AdminFeatures -->|Quản lý sách| ManageBooks[Quản lý sách]
    AdminFeatures -->|Quản lý phiếu mượn| ManageLoans[Quản lý phiếu mượn]
    AdminFeatures -->|Quản lý thành viên| ManageMembers[Quản lý thành viên]
    AdminFeatures -->|Quản lý tác giả| ManageAuthors[Quản lý tác giả]
    AdminFeatures -->|Quản lý danh mục| ManageCategories[Quản lý danh mục]
    AdminFeatures -->|Báo cáo| Reports[Báo cáo thống kê]
    
    MemberArea --> MemberDashboard[Dashboard Member]
    MemberDashboard --> MemberFeatures{Chức năng Member}
    MemberFeatures -->|Duyệt sách| BrowseBooks[Duyệt sách]
    MemberFeatures -->|Mượn sách| RequestLoan[Yêu cầu mượn sách]
    MemberFeatures -->|Xem phiếu mượn| ViewMyLoans[Xem phiếu mượn của tôi]
    MemberFeatures -->|Trả sách| ReturnBook[Yêu cầu trả sách]
    
    BrowseBooks --> SearchFilter[Tìm kiếm/Lọc sách]
    SearchFilter --> BookDetails[Xem chi tiết sách]
    BookDetails --> RequestLoan
    
    RequestLoan --> PaymentFlow[Luồng thanh toán]
    PaymentFlow --> PayOSIntegration[Tích hợp PayOS]
    PayOSIntegration --> PaymentSuccess{Thanh toán thành công?}
    PaymentSuccess -->|Có| LoanActivated[Phiếu mượn được kích hoạt]
    PaymentSuccess -->|Không| PaymentFailed[Thanh toán thất bại]
    
    ViewMyLoans --> LoanDetails[Xem chi tiết phiếu mượn]
    LoanDetails --> PaymentFlow
    LoanDetails --> ReturnBook
    
    ManageLoans --> CreateLoan[Tạo phiếu mượn]
    ManageLoans --> ApproveLoan[Duyệt phiếu mượn]
    ManageLoans --> ProcessReturn[Xử lý trả sách]
    CreateLoan --> PaymentFlow
    ApproveLoan --> PaymentFlow
    
    ProcessReturn --> CheckFine{Quá hạn?}
    CheckFine -->|Có| FinePayment[Thanh toán phí phạt]
    CheckFine -->|Không| CompleteReturn[Hoàn tất trả sách]
    FinePayment --> PaymentFlow
    PaymentFlow --> CompleteReturn
    
    LoanActivated --> End([Kết thúc])
    PaymentFailed --> End
    CompleteReturn --> End
```

## Ghi Chú

- **Payment Status**: `Pending`, `Paid`, `Failed`, `Cancelled`
- **Loan Status**: `Pending`, `Borrowed`, `Returned`, `Rejected`, `Overdue`
- **User Roles**: `Admin`, `Librarian`, `Member`
- **Payment Types**: `LoanFee`, `Fine`
- **Payment Methods**: `PayOS`, `OnDelivery`

