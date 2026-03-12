export interface LoginRequest {
  email: string;
  password: string;
  tenantId: string;
}

export interface RegisterRequest {
  email: string;
  password: string;
  firstName: string;
  lastName: string;
  tenantId: string;
  roleName: string;
}

export interface RefreshTokenRequest {
  refreshToken: string;
  tenantId: string;
}

export interface LogoutRequest {
  refreshToken?: string;
  revokeAllSessions: boolean;
}

export interface ForgotPasswordRequest {
  email: string;
  tenantId: string;
  newPassword: string;
}

export interface UserDto {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  isActive: boolean;
  roles: string[];
}

export interface AuthenticationResponse {
  accessToken: string;
  refreshToken: string;
  user: UserDto;
}
